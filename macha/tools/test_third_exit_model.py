#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only
"""Independent finite model of a single-input tree, not Terraria or C# execution."""
from itertools import product
from collections import deque
import random

# Physical side pairs, independent of the exporter's exit arithmetic.
PAIRS = (((0,3),(1,2)), ((0,1),(2,3)))

def native_model(nodes, root, frames):
    # Queue traversal over a monochromatic acyclic graph. Each node is unique.
    q=deque([(root,None)]); seen={root}; outputs=[]
    while q:
        node,incoming=q.popleft()
        links,kind=nodes[node]
        if kind=='out': outputs.append(node)
        allowed=links.keys()
        if kind=='junction':
            allowed=[b if a==incoming else a for a,b in PAIRS[frames[node]] if incoming in (a,b)]
        for d in (2,0,1,3):
            if d in allowed and d in links and links[d] not in seen:
                nxt=links[d]; seen.add(nxt);q.append((nxt,(d+2)%4))
    return outputs,seen

def compile_model(nodes,root):
    active=set(); inactive=set(); instructions={}
    def omit(node,parent):
        assert node not in active and node not in inactive
        inactive.add(node)
        for nxt in nodes[node][0].values():
            if nxt!=parent: omit(nxt,node)
    def walk(node,prev,incoming):
        assert node not in active and node not in inactive
        active.add(node);links,kind=nodes[node]
        children={d:n for d,n in links.items() if n!=prev}
        if kind=='junction':
            for d,n in children.items():
                if d in (3-incoming,incoming^1): walk(n,node,(d+2)%4)
                else: omit(n,node)
            instructions[node]=(kind,incoming,{d:n for d,n in children.items() if d in (3-incoming,incoming^1)})
        else:
            assert len(children)<=1
            instructions[node]=(kind,incoming,children)
            for d,n in children.items(): walk(n,node,(d+2)%4)
    walk(root,None,None);assert active|inactive==set(nodes) and not active&inactive
    def execute(frames):
        node=root;out=[]
        while node is not None:
            kind,side,children=instructions[node]
            if kind=='out':out.append(node)
            if kind=='junction':node=children.get(3-side if frames[node]==0 else side^1)
            else:node=next(iter(children.values()),None)
        return out
    return execute,inactive

rng=random.Random(4304);cases=0
# Build independent port-labelled trees; inactive spurs can themselves branch.
# No geometric claim is made for arbitrary abstract trees.
for entry in range(4):
    for trial in range(32):
        nodes={0:({},'root')};junctions=[]
        def add(parent,side,kind):
            n=len(nodes);nodes[n]=({(side+2)%4:parent},kind);nodes[parent][0][side]=n;return n
        def chain(parent,side,depth):
            if depth==0 or (depth<3 and rng.random()<.35):
                add(parent,side,'out');return
            j=add(parent,side,'junction');junctions.append(j);inc=(side+2)%4
            straight=(inc+2)%4;spur=add(j,straight,'wire');add(spur,straight,'out');add(spur,(straight+1)%4,'out')
            for direction in (3-inc,inc^1):
                if rng.random()<.8:chain(j,direction,depth-1)
        chain(0,(entry+2)%4,3)
        run,dead=compile_model(nodes,0)
        for bits in product((0,1),repeat=len(junctions)):
            frames=dict(zip(junctions,bits));want,seen=native_model(nodes,0,frames)
            assert run(frames)==want and not dead&seen
            cases+=1
print(f'PASS: {cases} abstract tree/orientation cases, four entry sides, ordered outputs and inactive spur isolation (Python model only).')
