#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only
"""Regenerate editable SVGs from anonymized benchmark CSVs."""
from pathlib import Path
import csv, html
D=Path(__file__).resolve().parent; A=D/'assets'; A.mkdir(exist_ok=True)
BG='#101923'; FG='#e2e8f0'; MUT='#9cacc0'; TRACK='#202d3b'; GRAY='#70869c'; BLUE='#4c90d3'; GREEN='#42c69a'; GOLD='#edb85e'; PURPLE='#b2a4e8'
def txt(x,y,s,size=16,color=FG,weight=400,anchor='start'):
    return f'<text x="{x}" y="{y}" font-size="{size}" fill="{color}" font-weight="{weight}" text-anchor="{anchor}">{html.escape(str(s))}</text>'
def rect(x,y,w,h,c,rx=5): return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" fill="{c}"/>'
def svg(name,w,h,title,desc,parts):
    (A/name).write_text(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" role="img" aria-labelledby="title desc"><title id="title">{html.escape(title)}</title><desc id="desc">{html.escape(desc)}</desc><g font-family="system-ui,Segoe UI,Arial,sans-serif">'+rect(0,0,w,h,BG,12)+''.join(parts)+'</g></svg>\n',encoding='utf-8')
def load(name):
    with (D/'data'/name).open() as f: return list(csv.DictReader(f))
def head(title,sub): return [txt(30,41,title,26,weight=700),txt(30,68,sub,14,MUT)]
def legend(items,y=91):
    p=[]; x=30
    for label,color in items:
        p.extend([rect(x,y-11,12,12,color,2),txt(x+19,y,label,13)]); x+=19+len(label)*7.5+24
    return p
modes=['generic','v2','v3','v3.1','v3.2','v3.3','v3.5','v4.0','v4.1']
rows=load('backend-rc2-medians.csv'); old=load('backend-rc1-medians.csv'); live=load('gameplay-rc2.csv'); prior=load('gameplay-rc1-comparison.csv')
def med(work,mode,data=rows):return float(next(r['median_ns'] for r in data if r['workload']==work and r['mode']==mode))
base=med('rgb-mixed','generic'); last=med('rgb-mixed','v4.1'); peak=med('rgb-mixed','generic',old)/med('rgb-mixed','v4.1',old)
p=head('WireWarp | Mixed RGB backend','RC2 · 1,000 events · 7 rounds · median ms/event (lower is better)')
for j,m in enumerate(modes):
    y=91+j*37;v=med('rgb-mixed',m);p.extend([txt(30,y+19,m,16,weight=600),rect(125,y,510,23,TRACK),rect(125,y,510*v/max(med('rgb-mixed',i) for i in modes),23,GREEN if m=='v4.1' else GRAY if j==0 else BLUE),txt(651,y+18,f'{v/1e6:.3f}',16)])
p.extend([txt(30,454,f'{base/last:.3f}× faster  |  {(1-last/base)*100:.2f}% less backend time',22,GREEN,700),txt(30,481,f'Prior RC1 peak: {peak:.3f}×. Same engine; independent sessions vary.',15,MUT),txt(30,505,'Same graph, trace and executable within RC2. Not a universal speedup.',14,MUT)])
svg('backend-performance.svg',800,530,'Mixed RGB backend benchmark','RC2 nine-mode comparison with historical RC1 peak.',p)
p=head('WireWarp | Live RGB gameplay','Draw-callback Hz (FPS proxy) · nominal workload labels · separate 30 s runs')+legend([('RC1 generic',GRAY),('RC1 AOT',BLUE),('RC2 AOT',GREEN)])
for j,hz in enumerate(['60','120']):
    y=120+j*109; p.append(txt(30,y+31,hz+' Hz',16,weight=600))
    values=[float(next(r['draw_hz'] for r in prior if r['clock_label']==hz and r['backend_mode']==m)) for m in ['generic','v4.1']]+[float(next(r['draw_hz'] for r in live if r['clock_label']==hz))]
    for k,(v,c) in enumerate(zip(values,[GRAY,BLUE,GREEN])):
        yy=y+26*k;p.extend([rect(125,yy,515,19,TRACK),rect(125,yy,515*v/61,19,c),txt(655,yy+15,f'{v:.2f}',16)])
    p.append(txt(125,y+90,f'+{(values[-1]/values[0]-1)*100:.1f}% RC2 AOT vs RC1 generic (cross-session)',13,GREEN))
p.extend([txt(30,354,'Fast frontend and historical legacy campfires in every run shown.',14,MUT),txt(30,376,'Not GPU presentation or actual input frequency; no new V4.2 measurement.',14,MUT)])
svg('gameplay-performance.svg',800,400,'Live RGB gameplay','RC1 generic, RC1 AOT and RC2 AOT for 60/120 workloads.',p)
p=head('WireWarp | Workload speedups','RC2 · ratio of same-executable medians (generic / V4.1) · higher is better')
works=['rgb-port-2','rgb-port-3','rgb-port-8','rgb-port-9','rgb-mixed','synthetic-chain','synthetic-fanout','synthetic-hybrid','synthetic-mixed']; ratios=[med(w,'generic')/med(w,'v4.1') for w in works];maxv=max(ratios)*1.05
for j,(w,v) in enumerate(zip(works,ratios)):
    y=91+j*37;p.extend([txt(30,y+18,w.replace('rgb-','RGB ').replace('synthetic-','Synthetic '),15,weight=600),rect(205,y,440,22,TRACK),rect(205,y,440*v/maxv,22,GREEN if j<5 else BLUE),txt(660,y+17,f'{v:.2f}×',16)])
p.extend([txt(30,453,'Fixed ports: 100 events; mixed RGB: 1,000; synthetic: 100,000.',14,MUT),txt(30,477,'Seven rounds each. Fallback remains available; not every circuit benefits.',14,MUT)])
svg('workload-performance.svg',800,505,'Workload speedups','RC2 fixed ports and synthetic workload medians.',p)
stages=[r for r in load('backend-rc2-stages.csv') if r['workload']=='mixed']; fields=['wire_ns','gates_ns','flush_ns','clear_ns','dispatch_ns','commit_ns'];colors=[BLUE,GREEN,GOLD,PURPLE,GRAY,'#d16e84'];labs=['Wire','Gate','Flush','Clear','Dispatch','Commit']
p=head('WireWarp | Backend stage profile','RC2 · instrumented mixed RGB trace · total ms over 1,000 events')+legend(list(zip(labs,colors)))
maxv=max(sum(float(r[f]) for f in fields)/1e6 for r in stages)
for i,r in enumerate(stages):
    y=124+i*52; x=125; total=sum(float(r[f]) for f in fields)/1e6;p.append(txt(30,y+19,r['mode'],16,weight=600));p.append(rect(x,y,530,25,TRACK))
    for field,c in zip(fields,colors):
        v=float(r[field])/1e6; w=530*v/maxv;p.append(rect(x,y,w,25,c,0)); x+=w
    p.append(txt(670,y+18,f'{total:.1f}',15))
p.extend([txt(30,404,'Raw instrumented phases; clock overhead not subtracted.',14,MUT),txt(30,427,'Stage profiles are separate runs, not the headline uninstrumented medians.',14,MUT)])
svg('backend-stages.svg',800,450,'Backend stage profile','RC2 mixed stage sums across five modes.',p)
p=head('WireWarp | Gameplay bottleneck','RC2 · average update time · approximate stage budget; backend compute overlaps')+legend([('Apply outputs',BLUE),('Wait / decode',GOLD),('Other',GRAY)])
for j,r in enumerate(live):
    hz=r['clock_label'];total=1000/float(r['update_hz']);apply=float(r['apply_ms_per_update']);wait=float(r['wait_decode_ms_per_update']);other=total-apply-wait;y=120+j*130;x=30
    p.append(txt(30,y,hz+f' Hz nominal  |  {total:.2f} ms/update',18,weight=600))
    for v,c in zip([apply,wait,other],[BLUE,GOLD,GRAY]):
        w=740*v/total;p.append(rect(x,y+15,w,30,c,0));x+=w
    p.append(txt(30,y+70,f'Apply {apply:.3f} ms  ·  Wait/decode {wait:.3f} ms  ·  Other ~{other:.2f} ms',15))
    p.append(txt(30,y+92,f'Output application: {100*apply/total:.1f}% of update interval',14,MUT))
p.append(txt(30,376,'120 Hz historical circuit remains frontend-bound; V4.2 retains the RC2 engine.',14,MUT))
svg('gameplay-budget.svg',800,402,'Gameplay bottleneck','Approximate output application and wait/decode shares from RC2.',p)
p=head('WireWarp | V4.3 execution pipeline','One Setup · automatic active-world selection · one backend and named pipe')
def stage(y,a,b,w=590,x=105,color='#1d3344'):
    return [rect(x,y,w,52,color),txt(x+w/2,y+21,a,17,FG,700,'middle'),txt(x+w/2,y+40,b,13,'#b8c9d6',400,'middle')]
def down(x,y,h=15):
    return f'<path d="M{x} {y} v{h} l-5 -5 m5 5 l5 -5" fill="none" stroke="{MUT}" stroke-width="2"/>'
p+=stage(91,'Automatic setup','Detect exact 1×2 modules • export and specialize graph')
p.append(down(400,143));p+=stage(161,'Terraria frontend + named pipe','Capture ordered input activations • existing tick schedule')
p.append(down(400,213));p.append(rect(30,231,740,150,'#243445',8));p.append(txt(400,255,'One macha backend',17,FG,700,'middle'))
p+=stage(269,'Conventional AOT','V4.1 packed gates and continuations',350,45,'#1d3344')
p+=stage(269,'JunctionGate extension','Optional state-dependent routing',350,405,'#194a40')
p.append(txt(400,352,'Shared frame processing • ordered outputs • next-wave scheduling',13,MUT,400,'middle'))
p.append(txt(400,369,'Ordinary graphs retain their original AOT path',13,MUT,400,'middle'))
p.append(down(400,381));p+=stage(399,'Compact16 / original RLE','Lossless response • fallback for large IDs / repeats')
p.append(down(400,451));p+=stage(469,'Terraria frontend','Ordered device application • guarded module state')
p.extend([txt(30,552,'Ordinary graph hash mismatch: generic fallback. Module graphs are identity-bound.',14,MUT),txt(30,575,'Unsupported module configurations remain native; no universal parity claim.',14,MUT),txt(30,598,'Fast frontend by default; native campfires default; legacy campfires optional.',14,MUT)])
svg('architecture.svg',800,622,'WireWarp V4.3 architecture','Automatic setup and shared backend for conventional AOT and supported JunctionGate routing.',p)
p=head('WireWarp | Optimization milestones','Architecture improvements · measured claims scoped to tested workloads')
items=[('V3.1','Lazy control parity','Deferred redundant control writes; original wave semantics.'),('V3.2','Selective trigger masks','98.62% of mask-block storage avoided on the RGB graph.'),('V3.5','Compiled wire execution','128,407 / 131,748 wires eligible in RC2 RGB.'),('V3.6–7','Indexed / compiled frontend','Direct dispatch, reusable buffers, reduced allocations.'),('V3.8','Compact IPC','2 vs 8 bytes per eligible singleton record (75% smaller).'),('V3.9','Device specialization','Ordered chimney and legacy campfire writes; native fallback.'),('V4.0','Packed gate descriptors','8 bytes per descriptor; 327,611 gates eligible in RGB.'),('V4.1','Wave-local continuations','8 vs 16 bytes per eligible x64 queue record; ordered fallback.'),('V4.2','Release and startup','Validated setup/launch, fast default and graph-mismatch fallback.'),('V4.3','Targeted JunctionGate support','Mutable junction routing, one runner and automatic world selection.')]
for j,(v,a,b) in enumerate(items):
    y=91+j*57;p.extend([rect(30,y,118,45,'#1d3344' if j<8 else '#194a40'),txt(89,y+27,v,14,FG,700,'middle'),txt(166,y+17,a,16,FG,700),txt(166,y+36,b,13,MUT)])
p.append(txt(30,679,'Structural storage/encoding improvements do not equal total RAM or FPS savings.',13,MUT))
svg('optimization-milestones.svg',800,702,'Optimization milestones','Version milestones with scoped structural improvements.',p)
# Historical Windows DJ1 standalone microkernel, NOT integrated gameplay.
dj=load('dynamic-dj1-windows.csv')
p=head('WireWarp | Dynamic junction kernel','DJ1 · Windows standalone synthetic median · nanoseconds per operation')+legend([('Fixed',BLUE),('Dynamic',GREEN)])
maxv=max(float(r['dynamic_ns']) for r in dj)
for j,r in enumerate(dj):
    y=126+j*91;f=float(r['fixed_ns']);d=float(r['dynamic_ns']);p.append(txt(30,y,r['workload'],16,weight=600));p.append(txt(770,y,f'+{100*(d/f-1):.1f}%',16,GOLD,600,'end'))
    for i,(v,c) in enumerate([(f,BLUE),(d,GREEN)]):
        yy=y+10+i*25;w=560*v/maxv;p.append(rect(30,yy,560,18,TRACK));p.append(rect(30,yy,w,18,c));p.append(txt(610,yy+14,f'{v:.3f} ns',14))
p.extend([txt(30,416,'Seven rounds; equal shift/route mix. Full 12-workload overhead range: +8.5–23.1%.',14,MUT),txt(30,440,'Not Sim, IPC, Terraria gameplay or new V4.3 native performance.',14,MUT)])
svg('dynamic-kernel.svg',800,465,'Historical dynamic junction microkernel','Three standalone Windows DJ1 median cases, fixed vs dynamic; not gameplay.',p)
# V4.3 acceptance: actual native matrix, separated from historical kernel and live data.
v43=load('v43-native-medians.csv')
colors=[GRAY,PURPLE,BLUE,GREEN,GOLD]
modes43=['dynamic-generic','isolated-generic','mixed-v4.0','mixed-v4.1','ordinary-v4.1']
p=head('WireWarp | Native dynamic + static routing','V4.3 RC1 Fix 2 · 100,000 events × 7 rounds · median ns/event')
p+=legend([('Dynamic generic',GRAY),('Isolated generic',PURPLE),('Mixed V4.0',BLUE)],91)
p+=legend([('Mixed V4.1',GREEN),('Direct V4.1',GOLD)],113)
for j,work in enumerate(['matrix','mixed','static']):
    y=145+j*151;p.append(txt(30,y,work.capitalize(),17,weight=700))
    for k,m in enumerate(modes43):
        row=next((r for r in v43 if r['workload']==work and r['mode']==m),None)
        if row is None:continue
        v=float(row['median_ns']); yy=y+10+k*24
        p.extend([rect(30,yy,580,17,TRACK),rect(30,yy,580*v/2200,17,colors[k]),txt(630,yy+13,f'{v:,.1f}',14)])
p.extend([txt(30,608,'Static mixed V4.1 vs direct V4.1: −2.78% median time; ranges overlap.',14,MUT),txt(30,631,'Synthetic backend only. No Terraria tile application, rendering or live IPC.',14,MUT)])
svg('dynamic-native-v43.svg',800,655,'V4.3 native synthetic execution','Matrix, mixed and static execution median ns per event across seven rounds.',p)
newlive=load('gameplay-v43.csv')
p=head('WireWarp | Ordinary RGB regression','Live draw-callback Hz · V4.1 AOT · fast frontend · nominal clock labels')+legend([('Historical RC2',GRAY),('V4.3 RC1 Fix 2',GREEN)])
for j,hz in enumerate(['60','120']):
    a=float(next(r['draw_hz'] for r in live if r['clock_label']==hz));b=float(next(r['draw_hz'] for r in newlive if r['clock_label']==hz));y=126+j*110
    p.append(txt(30,y,hz+' workload',17,weight=700))
    for k,(v,c) in enumerate([(a,GRAY),(b,GREEN)]):
        yy=y+10+k*26;p.extend([rect(30,yy,580,19,TRACK),rect(30,yy,580*v/60,19,c),txt(630,yy+15,f'{v:.3f} Hz',15)])
    p.append(txt(30,y+82,f'{(b/a-1)*100:+.2f}% draw rate vs historical RC2 (separate runs)',14,MUT))
p.extend([txt(30,350,'265,320,722 outputs applied · zero missing in the two V4.3 runs.',16,GREEN,700),txt(30,375,'Legacy campfires; 30-second runs. FPS proxy, not GPU presentation.',14,MUT),txt(30,398,'No full dynamic RGB matrix measurement; historical profile not reverified.',14,MUT)])
svg('gameplay-v43.svg',800,420,'V4.3 ordinary RGB regression','Historical RC2 and V4.3 live draw-callback rates, with activation integrity.',p)

# Final targeted branch acceptance; separate from historical experimental measurements.
targeted=load('gameplay-v43-targeted.csv')
p=head('WireWarp | V4.3 RGB acceptance','Draw-callback Hz · V4.1 AOT · fast frontend · separate 30 s runs')
p+=legend([('V4.2 baseline (RC2)',GRAY),('Earlier V4.3 RC1',BLUE),('V4.3 targeted',GREEN)])
for j,hz in enumerate(['60','120']):
    vals=[float(next(r['draw_hz'] for r in source if r['clock_label']==hz)) for source in (live,newlive,targeted)]
    y=122+j*129;p.append(txt(30,y,hz+' workload',17,weight=700))
    for k,(v,c) in enumerate(zip(vals,(GRAY,BLUE,GREEN))):
        yy=y+10+k*25;p.extend([rect(30,yy,575,18,TRACK),rect(30,yy,575*v/60,18,c),txt(625,yy+14,f'{v:.3f} Hz',15)])
    p.append(txt(30,y+103,f'{(vals[2]/vals[0]-1)*100:+.2f}% vs V4.2 baseline; not a controlled speedup claim',14,MUT))
total=sum(int(r['applied']) for r in targeted)
p.extend([txt(30,400,f'{total:,} applied outputs · zero missing (targeted acceptance).',16,GREEN,700),txt(30,424,'Legacy campfires; nominal workloads; draw callbacks are an FPS proxy.',14,MUT),txt(30,447,'Targeted runs precede startup-only QoL; no dynamic RGB matrix timing.',14,MUT)])
svg('gameplay-v43-targeted.svg',800,470,'Targeted V4.3 ordinary RGB regression','V4.2 historical baseline, experimental V4.3 RC1 and targeted V4.3 acceptance.',p)
