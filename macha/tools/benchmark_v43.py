#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only
"""Run synthetic DJ3c2c matrix/isolated AOT benchmark in an isolated copy.
Do not overwrite user's normal AOT specialization or executable.
"""
import argparse, csv, datetime, os, pathlib, shutil, statistics, subprocess, sys, tempfile
ROOT=pathlib.Path(__file__).resolve().parents[1]
IGNORE=shutil.ignore_patterns('.git','.zig-cache','zig-out*','__pycache__','bin','obj','logs','profiles','fixtures','*.exe','*.dll','*.tmod','*.wld','*.twld','*.wwld','*.wwir','*.wwio','*.wwdp','*.wwdj','*.zip','*.log')

def run(cwd,log,args):
    if hasattr(sys.stdout,'reconfigure'):sys.stdout.reconfigure(errors='backslashreplace')
    print('>',subprocess.list2cmdline([str(a) for a in args]),flush=True)
    with log.open('a',encoding='utf-8') as f:
        f.write('\n> '+subprocess.list2cmdline([str(a) for a in args])+'\n');f.flush()
        # The capture decoder is UTF-8; make Python children use the same encoding.
        env=dict(os.environ, PYTHONIOENCODING='utf-8:backslashreplace')
        with subprocess.Popen([str(a) for a in args],cwd=cwd,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,encoding='utf-8',errors='replace') as p:
            for line in p.stdout:
                print(line,end='',flush=True);f.write(line)
            if p.wait()!=0:raise subprocess.CalledProcessError(p.returncode,args)

def summarize(log,out,events,rounds):
    modes=['dynamic-generic','isolated-generic','mixed-v4.0','mixed-v4.1','ordinary-v4.1'];data={}
    for line in log.read_text(encoding='utf-8').splitlines():
        f=line.strip().split(',')
        if len(f)!=10 or f[0] not in ('matrix','mixed','static') or f[1] not in modes:continue
        work,mode=f[:2];r,n,elapsed,per,outputs,checks,shifts,routes=map(int,f[2:]);
        if n!=events or not 1<=r<=rounds or elapsed<=0:raise ValueError('invalid native benchmark row')
        data.setdefault((work,mode),[]).append((r,elapsed/n,outputs,checks,shifts,routes))
    result=[]
    for work in ('matrix','mixed','static'):
        expected_modes=modes if work=='static' else modes[:-1]
        counts=None
        for mode in expected_modes:
            rows=data.get((work,mode),[])
            if sorted(r[0] for r in rows)!=list(range(1,rounds+1)):raise ValueError(f'missing/duplicate rounds {work}/{mode}')
            signatures={r[2:] for r in rows}
            if len(signatures)!=1:raise ValueError(f'work count changed {work}/{mode}')
            signature=next(iter(signatures));counts=signature if counts is None else counts
            if signature!=counts:raise ValueError(f'work count differs across modes {work}')
            ns=[r[1] for r in rows];result.append(dict(workload=work,mode=mode,events=events,rounds=rounds,median_ns=statistics.median(ns),min_ns=min(ns),max_ns=max(ns),outputs=signature[0],checks=signature[1],shifts=signature[2],routes=signature[3]))
    with out.open('w',newline='',encoding='utf-8') as f:
        w=csv.DictWriter(f,fieldnames=list(result[0]));w.writeheader();w.writerows(result)
    for r in result:print(f"{r['workload']:6} {r['mode']:18} median {r['median_ns']:.3f} ns/event [{r['min_ns']:.3f}, {r['max_ns']:.3f}]")
    md={(r['workload'],r['mode']):r['median_ns'] for r in result}
    overhead=100*(md['static','mixed-v4.1']/md['static','ordinary-v4.1']-1)
    print(f'Static-only mixed dispatcher vs direct ordinary V4.1: {overhead:+.2f}% median time. Review >5% repeatable overhead.')
    if overhead>5:print('REVIEW REQUIRED: >5% median overhead in synthetic static-only trace; investigate/repeat before stable mixed-mode promotion.')
    return overhead

def benchmark(stage,logdir,events=100000,rounds=7):
    logdir.mkdir(parents=True,exist_ok=True);log=logdir/'matrix-native.log'
    run(stage,log,[sys.executable,'tools/dj43_matrix.py','--write','fixtures/dj43.wwld'])
    run(stage,log,[sys.executable,'tools/aot_generate.py','fixtures/dj43.wwir','--mode','v4.1'])
    run(stage,log,['zig','build','dynamic-bench','--release=fast','--','fixtures/dj43.wwld',events,rounds])
    overhead=summarize(log,logdir/'matrix-native-medians.csv',events,rounds)
    print('Synthetic backend measurements only; no Terraria gameplay, no real 120x66 matrix timing. Logs:',logdir)
    return overhead

def main():
    p=argparse.ArgumentParser();p.add_argument('--events',type=int,default=100000);p.add_argument('--rounds',type=int,default=7);a=p.parse_args()
    if not 1<=a.events<=1000000 or not 1<=a.rounds<=20:p.error('invalid events/rounds')
    if subprocess.check_output(['zig','version'],text=True).strip()!='0.16.0':raise RuntimeError('Zig 0.16.0 required')
    logdir=ROOT/'logs'/('v43-matrix-'+datetime.datetime.now().strftime('%Y%m%d-%H%M%S-%f'))
    with tempfile.TemporaryDirectory(prefix='WireWarp-v43-bench-') as tmp:
        stage=pathlib.Path(tmp)/'macha';shutil.copytree(ROOT,stage,ignore=IGNORE);benchmark(stage,logdir,a.events,a.rounds)
if __name__=='__main__':main()
