# SPDX-License-Identifier: GPL-3.0-only
"""Resolve the active local world for the shared Setup and Launch workflow."""
import ctypes, json, os, re, sys, tempfile
from pathlib import Path
from hashlib import sha256
from compose_mixed_graph import compose

def process_started(pid):
    if os.name != 'nt':
        return None
    from ctypes import wintypes
    k = ctypes.WinDLL('kernel32', use_last_error=True)
    k.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
    k.OpenProcess.restype = wintypes.HANDLE
    k.CloseHandle.argtypes = [wintypes.HANDLE]
    k.GetProcessTimes.argtypes = [wintypes.HANDLE] + [ctypes.POINTER(wintypes.FILETIME)] * 4
    k.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
    k.WaitForSingleObject.restype = wintypes.DWORD
    h = k.OpenProcess(0x1000 | 0x100000, False, pid)
    if not h:
        return None
    try:
        if k.WaitForSingleObject(h, 0) != 258:  # WAIT_TIMEOUT: still running
            return None
        a,b,c,d = (wintypes.FILETIME() for _ in range(4))
        if not k.GetProcessTimes(h, ctypes.byref(a), ctypes.byref(b), ctypes.byref(c), ctypes.byref(d)):
            return None
        return str((a.dwHighDateTime << 32) | a.dwLowDateTime)
    finally:
        k.CloseHandle(h)

def active_tickets(directory=None, started=process_started):
    directory=Path(directory or tempfile.gettempdir())
    tickets=[]
    for p in directory.glob('WireWarp-junction-v43-*.json'):
        try:
            if p.stat().st_size>16384: continue
            t=json.loads(p.read_text(encoding='utf-8-sig'));pid=t['pid']
            if type(pid) is not int or not 0<pid<2**32 or p.name!=f'WireWarp-junction-v43-{pid}.json': continue
            if t['version']!=1 or not isinstance(t['started'],str) or started(pid)!=t['started']: continue
            if t['state'] not in ('preparing','waiting','connected','native') or not isinstance(t['world'],str) or not isinstance(t['reason'],str): continue
            if not Path(t['world']).is_absolute(): continue
            kind=t.get('kind','junction')  # accept previous V4.3 module tickets
            if kind not in ('ordinary','junction'):continue
            if 'kind' in t and not (isinstance(t.get('generation'),str) and re.fullmatch(r'[0-9a-f]{32}',t['generation'])):continue
            if kind=='ordinary' and t.get('work') is not None:continue
            if kind=='junction' and t['state'] in ('waiting','connected'):
                work=t.get('work')
                if not isinstance(work,str):continue
                folder=Path(work)
                if not folder.is_absolute() or folder.parent.resolve()!=directory.resolve() or not re.fullmatch(rf'WireWarp-mixed-{pid}-[0-9a-f]{{32}}',folder.name) or not folder.is_dir():continue
            tickets.append(t)
        except (OSError, ValueError, KeyError, TypeError):continue
    return tickets

def select_ticket(tickets,explicit=None):
    # One default WireWarp pipe, just like V4.2. Refuse ambiguous active tickets.
    if len(tickets)>1:raise ValueError('Multiple WireWarp worlds active. Close all but one Terraria instance.')
    if not tickets:return None
    t=tickets[0]
    if explicit:
        p=Path(explicit.strip().strip('"')).resolve()
        world=Path(t['world']).resolve()
        if p!=world and p.suffix.lower() in ('.wld','.wwir','.wwio','.twld','.wwld'):p=p.with_suffix('')
        if p!=world:raise ValueError('WWORLD does not match the active WireWarp world.')
    return t

def still_waiting(t,discover=active_tickets):
    tickets=discover()
    return len(tickets)==1 and tickets[0]==t and t['state']=='waiting'

def prepare(t,discover=active_tickets):
    if not still_waiting(t,discover):raise ValueError('Active world changed before setup.')
    if t.get('kind','junction')=='ordinary':
        prefix=Path(t['world'])
        if not all(Path(str(prefix)+ext).is_file() for ext in ('.wwir','.wwio')):
            raise ValueError('Active world export pair missing. Wait for export or reload the world.')
        return prefix
    folder=Path(t['work'])
    names=('static.wwir','static.wwio','dynamic.wwir','dynamic.wwio','dynamic.wwdp')
    combined=compose(*[(folder/n).read_bytes() for n in names],ordinary_lanterns=True)
    if not still_waiting(t,discover):raise ValueError('JunctionGate world changed during composition.')
    for ext,raw in zip(('.wwir','.wwio','.wwdp'),combined):
        out=folder/('combined'+ext);temp=folder/('combined'+ext+'.tmp');temp.write_bytes(raw);temp.replace(out)
    print('Combined graph SHA-256:',sha256(combined[0]).hexdigest(),flush=True)
    return folder/'combined'
