# SPDX-License-Identifier: GPL-3.0-only
"""Compose two independently exported logical graphs for headless mixed AOT.

This is not a world classifier: coordinates alone cannot prove physical isolation.
The live caller must prove isolation before using a composed graph. The present
DynamicBound format supports no pump/teleporter/bulb extras and requires every
modeled lantern activation to be a shift. Reject rather than drop data.
"""
from dataclasses import dataclass
from hashlib import sha256
from pathlib import Path
import argparse
import struct
from aot_generate import MAGIC, Node, parse, topology
from aot_fixtures import grouped, nodes

LIMIT = 64 * 1024 * 1024
MAX_NODES = 1_000_000
MAGIC_DP = b'WWDJC2A\0'


def need(condition, message):
    if not condition:
        raise ValueError(message)


def pack(*values):
    return struct.pack('<' + 'I' * len(values), *values)


def groups(raw, n):
    need(44 + 4*n <= len(raw) <= LIMIT, 'bad file size')
    need(struct.unpack('<IIi', raw[:8] + raw[40:44]) == (MAGIC, 1, n), 'bad header')
    off = struct.unpack_from(f'<{n}I', raw, 44)
    need(off[0] == 44+4*n and off[-1] == len(raw) and all(b-a >= 4 for a,b in zip(off,off[1:])), 'bad group boundaries')
    return [raw[a:b] for a,b in zip(off,off[1:])]


def records(raw, fmt):
    size = struct.calcsize(fmt)
    count, = struct.unpack_from('<I', raw)
    need(count <= MAX_NODES and len(raw) == 4 + count*size, 'bad record count or size')
    return list(struct.iter_unpack(fmt, raw[4:]))


def record_group(rows, fmt):
    return pack(len(rows)) + b''.join(struct.pack(fmt, *r) for r in rows)


def coords_ok(x,y):
    return 0 <= x <= 100000 and 0 <= y <= 100000


@dataclass
class Part:
    graph: bytes
    io: bytes
    g: list
    maps: list
    positions: set

    @classmethod
    def read(cls, graph, io):
        groups(graph,6)
        g = parse(graph)
        topology(g)
        need(sum(map(len,g)) <= MAX_NODES, 'too many graph nodes')
        need(graph[8:40] == io[8:40], 'graph/IO world hash mismatch')
        ig = groups(io,8)
        need(all(x == pack(0) for x in ig[4:]), 'unsupported IO extras; no records discarded')
        maps = [records(x,fmt) for x,fmt in zip(ig,('<iiIB','<IiiB','<Iii','<Iii'))]
        positions = set()
        for k,rows in enumerate(maps):
            # Ordinary I/O may include repeated physical positions (e.g. input/output
            # timers). Within one part retain them. Across parts reject overlap.
            ids = set()
            for row in rows:
                if k==0: x,y,i,kind=row
                elif k==1: i,x,y,kind=row
                else: i,x,y=row
                need(coords_ok(x,y), 'out-of-range coordinate')
                positions.add((x,y))
                if k<2:
                    need(i < len(g[k]) and kind != 0 and kind == g[k][i].kind, 'IO port ID/type mismatch')
                else:
                    need(i in range(sum(map(len,g[:k])), sum(map(len,g[:k+1]))), 'IO node ID mismatch')
                need(i not in ids, 'duplicate mapped ID')
                ids.add(i)
            if k<2: need(len(ids)==len(g[k]), 'incomplete IO port map')
        return cls(graph,io,g,maps,positions)


def read_program(raw, part, *, ordinary_lanterns=False):
    need(80 <= len(raw) <= LIMIT and raw[:8] == MAGIC_DP, 'bad dynamic sidecar')
    need(raw[8:40] == sha256(part.graph).digest() and raw[40:72] == sha256(part.io).digest(), 'stale dynamic graph or IO')
    jc,tc = struct.unpack_from('<II',raw,72)
    need(0 < jc <= MAX_NODES and 0 < tc <= len(part.g[4]) and 80+9*jc <= len(raw), 'bad dynamic counts')
    js = list(struct.iter_unpack('<iiB',raw[80:80+9*jc]))
    need(len({(x,y) for x,y,_ in js})==jc and all(coords_ok(x,y) and s in (1,2) for x,y,s in js), 'invalid junction state/position')
    jpos = {(x,y) for x,y,_ in js}
    outs = {i:(x,y,k) for i,x,y,k in part.maps[1]}
    p=80+9*jc; tapes={}; total=0
    for _ in range(tc):
        need(p+8 <= len(raw), 'truncated tape header')
        wire,n = struct.unpack_from('<II',raw,p);p+=8
        need(wire < len(part.g[4]) and wire not in tapes and not part.g[4][wire].edges, 'invalid replacement wire')
        total+=n
        need(0<n and total<=MAX_NODES and p+28*n<=len(raw), 'invalid tape length')
        ops=list(struct.iter_unpack('<7I',raw[p:p+28*n]));p+=28*n
        need(ops[-1][0]==0,'tape must end with end opcode')
        for pc,op in enumerate(ops):
            tag,a,b,c,d,e,f=op
            # This composer admits only the proven output-only dynamic region.
            used={0:0,1:1,2:2,3:6,4:1}.get(tag)
            need(used is not None and not any(op[1+used:]), 'unsupported opcode or reserved operand')
            if tag==1: need(a in outs and outs[a][2]==31, 'invalid torch output')
            if tag==2:
                need(a<jc and b in outs and outs[b][2]==36, 'invalid shift target')
                x,y,_=outs[b];need((x,y+1)==js[a][:2], 'shift coordinate mismatch')
            if tag==3:
                need(a<jc and b<4 and all(pc<t<n for t in (c,d,e,f)), 'invalid route branch')
            if tag==4: need(pc<a<n, 'invalid jump')
            if tag in (1,2):need(pc+1<n,'unterminated instruction')
        tapes[wire]=ops
    need(p==len(raw), 'trailing program bytes')
    # Ensure no ordinary wire can change a modeled lantern, and no gate can reach a tape.
    O=len(part.g[0]); L=O+len(part.g[1]); W=sum(map(len,part.g[:4]))
    need(not any(outs[t-O][2]==36 and (not ordinary_lanterns or (outs[t-O][0],outs[t-O][1]+1) in jpos) for w in part.g[4] for t in w.edges if O<=t<L), 'ordinary lantern target')
    need(not any(w-W in tapes for gate in part.g[3] for w in gate.edges), 'gate reaches dynamic tape')
    for root in part.g[0]:
        if any(w-W in tapes for w in root.edges):
            need(all(O<=t<L for w in root.edges for t in part.g[4][w-W].edges), 'dynamic root reaches gate/lamp')
    return js,tapes,jpos


def compose(static_graph,static_io,dynamic_graph,dynamic_io,program, *, ordinary_lanterns=False):
    s=Part.read(static_graph,static_io);d=Part.read(dynamic_graph,dynamic_io)
    js,tapes,jpos=read_program(program,d)
    need(not s.positions & (d.positions | jpos), 'static/dynamic physical map overlap')
    need(ordinary_lanterns or not any(n.kind==36 for n in s.g[1]), 'ordinary lanterns not supported by current bound loader')
    if ordinary_lanterns:
        need(not any(k==36 and (x,y+1) in jpos for _,x,y,k in s.maps[1]), 'ordinary lantern overlaps modeled shift')
    counts=[len(a)+len(b) for a,b in zip(s.g,d.g)]
    need(sum(counts)<=MAX_NODES,'combined graph node limit')
    bases=[sum(counts[:i]) for i in range(5)]
    smap={n.id:bases[k]+i for k,g in enumerate(s.g) for i,n in enumerate(g)}
    dmap={n.id:bases[k]+len(s.g[k])+i for k,g in enumerate(d.g) for i,n in enumerate(g)}
    merged=[]
    for k in range(5):
        merged.append([Node(n.kind,m[n.id],tuple(m[e] for e in n.edges)) for part,m in ((s,smap),(d,dmap)) for n in part.g[k]])
    topology(merged)
    payload=[nodes(g) for g in merged]
    maps=[]
    for k,fmt in enumerate(('<iiIB','<IiiB','<Iii','<Iii')):
        rows=[]
        for part,m,off in ((s,smap,0),(d,dmap,len(s.g[k]))):
            for row in part.maps[k]:
                if k==0:x,y,i,kind=row;rows.append((x,y,i+off,kind))
                elif k==1:i,x,y,kind=row;rows.append((i+off,x,y,kind))
                else:i,x,y=row;rows.append((m[i],x,y))
        maps.append(record_group(rows,fmt))
    maps += [pack(0)]*3
    # New embedded identity includes both original raw graphs and I/O + initial program.
    h=sha256(b'WireWarp-composed-v1\0'+b''.join(sha256(x).digest() for x in (static_graph,static_io,dynamic_graph,dynamic_io,program))).digest()
    graph=grouped(payload,h);io=grouped(maps,h)
    side=bytearray(MAGIC_DP+sha256(graph).digest()+sha256(io).digest()+pack(len(js),len(tapes)))
    side.extend(b''.join(struct.pack('<iiB',*row) for row in js))
    for wire,ops in tapes.items():
        side.extend(pack(wire+len(s.g[4]),len(ops)))
        for op in ops:
            v=list(op)
            if v[0]==1:v[1]+=len(s.g[1])
            if v[0]==2:v[2]+=len(s.g[1])
            side.extend(pack(*v))
    # Revalidate the *result*, not just the two inputs.
    result=Part.read(graph,io);read_program(bytes(side),result,ordinary_lanterns=ordinary_lanterns)
    return graph,io,bytes(side)


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('static',type=Path);p.add_argument('dynamic',type=Path);p.add_argument('out',type=Path)
    p.add_argument('--ordinary-lanterns',action='store_true',help='Allow independent ordinary lanterns; physical guard is still required for live use.')
    args=p.parse_args()
    def f(prefix,ext):return Path(str(prefix)+ext)
    graph,io,side=compose(*(f(prefix,ext).read_bytes() for prefix,ext in [(args.static,'.wwir'),(args.static,'.wwio'),(args.dynamic,'.wwir'),(args.dynamic,'.wwio'),(args.dynamic,'.wwdp')]),ordinary_lanterns=args.ordinary_lanterns)
    dest=[f(args.out,e) for e in ('.wwir','.wwio','.wwdp')]
    need(not any(x.exists() for x in dest),'refuse to replace existing export')
    args.out.parent.mkdir(parents=True,exist_ok=True)
    for path,raw in zip(dest,(graph,io,side)):path.write_bytes(raw)
    print('COMPOSED (headless only):',sha256(graph).hexdigest())

if __name__=='__main__':main()
