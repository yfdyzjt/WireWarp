#!/usr/bin/env python3
"""Summarize native event journal; never count interrupted/failed events as complete."""
import argparse,csv,json,math,statistics
from pathlib import Path

FIELDS = ('event_id','x','y','status','native_wall_ms','game_process_cpu_ms','managed_allocated_bytes','gc0','gc1','gc2','before_frame_x','before_frame_y','after_frame_x','after_frame_y','campfire','campfire_calls','legacy_campfire_applied','campfire_bounds_rejected')

def summarize(directory):
    directory=Path(directory)
    meta=json.loads((directory/'session.json').read_text(encoding='utf-8'))
    if meta.get('schema')!=1 or meta.get('engine')!='terraria-native': raise ValueError('Unsupported session schema or engine')
    mode=meta.get('campfire','native')
    if mode not in ('native','legacy-1.4.4.9'): raise ValueError('Unknown campfire mode')
    started={}; terminal={}; notes=[]
    path=directory/'events.jsonl'
    lines=path.read_text(encoding='utf-8').splitlines() if path.exists() else []
    for i,line in enumerate(lines):
        try: event=json.loads(line)
        except json.JSONDecodeError:
            if i!=len(lines)-1: raise ValueError(f'Malformed journal record {i+1}')
            notes.append('Truncated final journal record ignored'); break
        kind=event.get('kind')
        if kind=='cancelled': notes.append(event.get('reason','cancelled')); continue
        if event.get('campfire',mode)!=mode: raise ValueError('Campfire mode mismatch')
        eid=event['event_id']
        if not isinstance(eid,int) or eid<1: raise ValueError('Invalid event ID')
        if kind=='started':
            if eid in started: raise ValueError('Duplicate start')
            started[eid]=event
        elif kind in ('completed','failed'):
            if eid not in started or eid in terminal: raise ValueError('Orphan/duplicate completion')
            if (event['x'],event['y'])!=(started[eid]['x'],started[eid]['y']): raise ValueError('Coordinate mismatch')
            ms=event['native_wall_ms']
            if not isinstance(ms,(int,float)) or not math.isfinite(ms) or ms<0: raise ValueError('Invalid elapsed time')
            terminal[eid]=event
        else: raise ValueError('Unknown journal record: '+str(kind))
    rows=[]; groups={}
    for eid,s in sorted(started.items()):
        t=terminal.get(eid,{})
        status=t.get('kind','incomplete')
        row=dict(event_id=eid,x=s['x'],y=s['y'],status=status)
        row.update({k:t.get(k) for k in FIELDS[4:10]})
        row['campfire']=mode
        for k in ('campfire_calls','legacy_campfire_applied','campfire_bounds_rejected'):
            row[k]=t.get(k)
        for prefix,snap in [('before',s.get('before',{})),('after',t.get('after',{}))]:
            for axis in ('x','y'): row[f'{prefix}_frame_{axis}']=snap.get(f'frame_{axis}')
        rows.append(row)
        if status=='completed': groups.setdefault((s['x'],s['y']),[]).append(t['native_wall_ms'])
    grouped=[]
    for (x,y),ms in sorted(groups.items()):
        grouped.append(dict(x=x,y=y,completed_events=len(ms),median_native_wall_ms=statistics.median(ms),min_native_wall_ms=min(ms),max_native_wall_ms=max(ms)))
    report=dict(schema=1,engine=meta['engine'],campfire=mode,session=meta,started=len(started),completed=sum(r['status']=='completed' for r in rows),failed=sum(r['status']=='failed' for r in rows),incomplete=sum(r['status']=='incomplete' for r in rows),by_coordinate=grouped,notes=notes)
    with (directory/'events.csv').open('w',encoding='utf-8',newline='') as f:
        w=csv.DictWriter(f,fieldnames=FIELDS);w.writeheader();w.writerows(rows)
    (directory/'summary.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    return report

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('session',type=Path);a=p.parse_args()
    r=summarize(a.session)
    print(json.dumps({k:v for k,v in r.items() if k!='session'},indent=2))
if __name__=='__main__': main()
