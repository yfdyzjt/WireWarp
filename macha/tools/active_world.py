# SPDX-License-Identifier: GPL-3.0-only
"""Startup-only local world tickets. No graph discovery or composition."""
import ctypes, json, os, re, tempfile
from pathlib import Path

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
    directory = Path(directory or tempfile.gettempdir())
    tickets = []
    for p in directory.glob('WireWarp-active-v042-*.json'):
        try:
            if p.stat().st_size > 16384:
                continue
            t = json.loads(p.read_text(encoding='utf-8-sig'))
            pid = t['pid']
            if type(pid) is not int or not 0 < pid < 2**32 or p.name != f'WireWarp-active-v042-{pid}.json':
                continue
            if t['version'] != 1 or not isinstance(t['started'], str) or started(pid) != t['started']:
                continue
            if t['state'] not in ('preparing', 'waiting', 'connected'):
                continue
            if not isinstance(t['world'], str) or not Path(t['world']).is_absolute():
                continue
            if not isinstance(t.get('generation'), str) or not re.fullmatch(r'[0-9a-f]{32}', t['generation']):
                continue
            tickets.append(t)
        except (OSError, ValueError, KeyError, TypeError):
            continue
    return tickets

def select_ticket(tickets, explicit=None):
    if len(tickets) > 1:
        raise ValueError('Multiple WireWarp worlds active. Close all but one Terraria instance.')
    if not tickets:
        return None
    t = tickets[0]
    if explicit:
        from quickstart import normalize
        if normalize(explicit) != Path(t['world']).resolve():
            raise ValueError('WWORLD does not match the active WireWarp world.')
    return t

def still_waiting(ticket, discover=active_tickets):
    tickets = discover()
    return len(tickets) == 1 and tickets[0] == ticket and ticket['state'] == 'waiting'
