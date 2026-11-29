#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only
"""Synthetic 120-column x 22-module logical graph, NOT a Terraria world.
Each control toggles 22 states. Each signal routes 22 modules, three outputs
per module (66 total). Static 128-gate mixed/fault workload is disjoint.
The graph uses artificial coordinates solely to test bound file formats.
"""
import argparse, hashlib, random, struct
from pathlib import Path
from aot_fixtures import grouped, nodes, Node, fixture
from aot_generate import parse, topology
C,R=120,22

def pack(*v):return struct.pack('<'+'I'*len(v),*v)
def op(tag,*v):return (tag,*v,*([0]*(6-len(v))))
def make(c=C,r=R):
    j=c*r; di=2*c; do=7*j; dw=di
    static=fixture(128,'mixed'); si,so,sl,sg,sw=map(len,static)
    counts=(di+si,do+so,sl,sg,dw+sw)
    bases=[sum(counts[:k]) for k in range(5)]
    mapping={};oldbase=0
    for k,g in enumerate(static):
        extra=(di,do,0,0,dw)[k]
        for n in g:mapping[n.id]=bases[k]+extra+n.id-oldbase
        oldbase+=len(g)
    groups=[[] for _ in range(5)]
    groups[0]=[Node(8,i,(bases[4]+i,)) for i in range(di)]
    groups[1]=[Node(36 if i%7==0 else 31,bases[1]+i,()) for i in range(do)]
    groups[4]=[Node(1 if i<c else 2,bases[4]+i,()) for i in range(dw)]
    for k,g in enumerate(static):
        groups[k].extend(Node(8 if k==0 else 31 if k==1 else n.kind,mapping[n.id],tuple(mapping[e] for e in n.edges)) for n in g)
    encoded=[nodes(g) for g in groups];h=hashlib.sha256(b''.join(encoded)).digest();graph=grouped(encoded,h)
    inputs=pack(di+si)+b''.join(struct.pack('<iiiB',i,1,i,8) for i in range(di+si))
    def out_pos(i):
        if i>=do:return (i-do,50)
        k,t=divmod(i,7);return (k*4+1,10) if t==0 else (k*4+(t-1)%3,12+(t-1)//3)
    outputs=pack(do+so)+b''.join(struct.pack('<iiiB',i,*out_pos(i),36 if i<do and i%7==0 else 31) for i in range(do+so))
    io=grouped([inputs,outputs]+[pack(0)]*5,h)
    states=b''.join(struct.pack('<iiB',i*4+1,11,1) for i in range(j))
    tapes=[]
    for col in range(c):tapes.append([op(2,i,7*i) for i in range(col*r,(col+1)*r)]+[op(0)])
    for col in range(c):
        tape=[];end=8*r
        for i in range(col*r,(col+1)*r):
            pc=len(tape)
            # N/S terminate. S entry (2): state 1 -> E/right, state 2 -> W/left.
            tape.append(op(3,i,2,end,pc+1,end,pc+5))
            tape.extend(op(1,7*i+k) for k in (4,5,6));tape.append(op(4,pc+8))
            tape.extend(op(1,7*i+k) for k in (1,2,3))
        tape.append(op(0));tapes.append(tape)
    side=b'WWDJC2A\0'+hashlib.sha256(graph).digest()+hashlib.sha256(io).digest()+pack(j,len(tapes))+states
    for i,t in enumerate(tapes):side+=pack(i,len(t))+b''.join(pack(*o) for o in t)
    # Generator's own graph validation (independent ordinary compiler format).
    topology(parse(graph))
    return graph,io,side,tapes

def check(c=C,r=R,events=10000):
    graph,io,side,tapes=make(c,r)
    assert side[8:40]==hashlib.sha256(graph).digest() and side[40:72]==hashlib.sha256(io).digest()
    j,n=struct.unpack_from('<II',side,72);assert (j,n)==(c*r,2*c)
    offset=80+9*j;decoded=[]
    for wi in range(n):
        wire,length=struct.unpack_from('<II',side,offset);offset+=8;assert wire==wi
        decoded.append([struct.unpack_from('<7I',side,offset+k*28) for k in range(length)]);offset+=28*length
    assert offset==len(side) and decoded==[list(t) for t in tapes]
    state=[1]*j;reference=[False]*c;total=shifts=routes=0; rng=random.Random(430)
    trace=list(range(c,2*c))+list(range(c))+list(range(c,2*c))+[rng.randrange(2*c) for _ in range(events)]
    for port in trace:
        col=port%c;ids=[];pc=0;tape=decoded[port]
        while True:
            tag,a,b,x,y,z,q=tape[pc]
            if tag==0:break
            if tag==1:ids.append(a)
            elif tag==2:state[a]=3-state[a];ids.append(b);shifts+=1
            elif tag==3:pc=(x,y,z,q)[3-b if state[a]==1 else b^1];routes+=1;continue
            elif tag==4:pc=a;continue
            else:raise AssertionError(tag)
            pc+=1
        if port<c:
            expected=[7*i for i in range(col*r,(col+1)*r)];reference[col]=not reference[col]
        else:expected=[7*i+k for i in range(col*r,(col+1)*r) for k in ((1,2,3) if reference[col] else (4,5,6))]
        assert ids==expected and state[col*r:(col+1)*r]==[2 if reference[col] else 1]*r
        total+=len(ids)
    assert state==[2 if v else 1 for v in reference for _ in range(r)]
    print(f'PASS: Python serialized synthetic matrix: {c} columns, {j} junctions, {len(trace)} events, {shifts} shifts, {routes} routes, {total} ordered output IDs; independent column-state oracle.')
    return graph,io,side
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--write',type=Path);p.add_argument('--columns',type=int,default=C);p.add_argument('--modules',type=int,default=R);a=p.parse_args()
    if not(1<=a.columns<=120 and 1<=a.modules<=22):p.error('supported synthetic size: 1–120 columns and 1–22 modules')
    data=check(a.columns,a.modules)
    if a.write:
        a.write.parent.mkdir(parents=True,exist_ok=True)
        for suffix,b in zip(('.wwir','.wwio','.wwdp'),data):a.write.with_suffix(suffix).write_bytes(b)
