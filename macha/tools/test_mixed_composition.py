# SPDX-License-Identifier: GPL-3.0-only
"""Independent graph composition tests and synthetic static graph writer."""
import argparse, struct, unittest
from hashlib import sha256
from pathlib import Path
from aot_generate import Node, parse, topology
from aot_fixtures import fixture, grouped, nodes
from compose_mixed_graph import Part, compose, pack, read_program, groups, record_group


def static_fixture(n=128, x=6000, y=5000, variant='mixed'):
    g=fixture(n,variant)
    # Ordinary serializer emits real input/output device types, not the zero
    # placeholders in the older backend-only benchmark fixtures.
    g[0]=[Node(8 if i==0 else 10,v.id,v.edges) for i,v in enumerate(g[0])]
    g[1]=[Node(31,v.id,v.edges) for v in g[1]]
    payload=[nodes(group) for group in g]
    h=sha256(b''.join(payload)).digest()
    maps=[record_group([(x+i,y,i,v.kind) for i,v in enumerate(g[0])],'<iiIB'),
          record_group([(i,x+i,y+2,v.kind) for i,v in enumerate(g[1])],'<IiiB'),
          record_group([(v.id,x+i,y+4) for i,v in enumerate(g[2])],'<Iii'),
          record_group([(v.id,x+i,y+6) for i,v in enumerate(g[3])],'<Iii')]
    return grouped(payload,h),grouped(maps+[pack(0)]*3,h)


def recorded():
    # Synthetic 1x2 module, artificial coordinates. 2 roots, 3 outputs, 2 tapes.
    g=[[Node(8,0,(5,)),Node(8,1,(6,))],[Node(36,2,()),Node(31,3,()),Node(31,4,())],[],[],[Node(1,5,()),Node(2,6,())]]
    h=sha256(b'synthetic-junction-fixture-v1').digest();graph=grouped([nodes(x) for x in g],h)
    io=grouped([record_group([(30,20,0,8),(25,23,1,8)],'<iiIB'),record_group([(0,30,22,36),(1,30,25,31),(2,31,23,31)],'<IiiB')]+[pack(0)]*5,h)
    def op(tag,*args):return pack(tag,*args,*([0]*(6-len(args))))
    program=b'WWDJC2A\0'+sha256(graph).digest()+sha256(io).digest()+pack(1,2)+struct.pack('<iiB',30,23,1)
    program+=pack(0,2)+op(2,0,0)+op(0)
    program+=pack(1,5)+op(3,0,3,1,3,1,3)+op(1,1)+op(0)+op(1,2)+op(0)
    return graph,io,program


class CompositionTests(unittest.TestCase):
    def setUp(self):self.s=static_fixture(32);self.d=recorded()
    def test_all_graph_ids_and_edges_remapped(self):
        g,i,p=compose(*self.s,*self.d)
        s,d,m=Part.read(*self.s),Part.read(*self.d[:2]),Part.read(g,i)
        counts=[len(a)+len(b) for a,b in zip(s.g,d.g)]
        self.assertEqual(list(map(len,m.g)),counts)
        for part,offset in [(s,[0]*5),(d,list(map(len,s.g)))]:
            remap={v.id:sum(counts[:k])+offset[k]+j for k,group in enumerate(part.g) for j,v in enumerate(group)}
            for group in part.g:
                for v in group:
                    actual=next(z for z in sum(m.g,[]) if z.id==remap[v.id]);self.assertEqual(actual.kind,v.kind)
                    self.assertEqual(actual.edges,tuple(remap[t] for t in v.edges))
        self.assertEqual(m.positions,s.positions|d.positions)
        js,tapes,_=read_program(p,m);old_js,old_tapes,_=read_program(self.d[2],d)
        self.assertEqual(js,old_js)
        for w,ops in old_tapes.items():
            expected=[]
            for op in ops:
                v=list(op)
                if v[0]==1:v[1]+=len(s.g[1])
                elif v[0]==2:v[2]+=len(s.g[1])
                expected.append(tuple(v))
            self.assertEqual(tapes[w+len(s.g[4])],expected)
        self.assertEqual(g[8:40],i[8:40]);self.assertEqual(p[8:40],sha256(g).digest());self.assertEqual(p[40:72],sha256(i).digest())
        self.assertEqual((g,i,p),compose(*self.s,*self.d))
    def test_dynamic_only(self):
        h=sha256(b"empty-static").digest();s=(grouped([nodes([])]*5,h),grouped([pack(0)]*7,h))
        g,i,p=compose(*s,*self.d);self.assertEqual(list(map(len,parse(g))),[2,3,0,0,2]);read_program(p,Part.read(g,i))
    def test_different_static_graphs(self):
        for variant in ('chain','fanout','mixed','hybrid'):
            for n in (2,17,128):
                g,i,p=compose(*static_fixture(n,variant=variant),*self.d)
                read_program(p,Part.read(g,i));topology(parse(g))
    def test_stale_program(self):
        p=bytearray(self.d[2]);p[8]^=1
        with self.assertRaisesRegex(ValueError,'stale'):compose(*self.s,*self.d[:2],bytes(p))
    def test_bad_program(self):
        for p in (self.d[2][:-1],self.d[2]+b'\0',b''):
            with self.assertRaises(ValueError):compose(*self.s,*self.d[:2],p)
    def test_overlap(self):
        # Place a static input exactly at the recorded dynamic input coordinate.
        x,y,_,_=Part.read(*self.d[:2]).maps[0][0]
        with self.assertRaisesRegex(ValueError,'overlap'):compose(*static_fixture(2,x,y),*self.d)
    def test_junction_overlap(self):
        x,y,_=read_program(self.d[2],Part.read(*self.d[:2]))[0][0]
        with self.assertRaisesRegex(ValueError,'overlap'):compose(*static_fixture(2,x,y),*self.d)
    def test_extras_rejected(self):
        gg=groups(self.s[1],8);gg[-1]=pack(1)+b'\0'*5
        with self.assertRaisesRegex(ValueError,'extras'):compose(self.s[0],grouped(gg,self.s[0][8:40]),*self.d)
    def test_wrong_io_hash(self):
        i=bytearray(self.s[1]);i[8]^=1
        with self.assertRaisesRegex(ValueError,'hash'):compose(self.s[0],bytes(i),*self.d)
    def test_static_lantern_rejected(self):
        g=parse(self.s[0]);g[1][0]=Node(36,g[1][0].id,())
        gg=groups(self.s[1],8);rows=Part.read(*self.s).maps[1];rows[0]=(*rows[0][:3],36)
        gg[1]=record_group(rows,'<IiiB')
        with self.assertRaisesRegex(ValueError,'lantern'):compose(grouped([nodes(k) for k in g],self.s[0][8:40]),grouped(gg,self.s[0][8:40]),*self.d)
    def test_reject_missing_map(self):
        gg=groups(self.s[1],8);gg[0]=pack(0)
        with self.assertRaisesRegex(ValueError,'incomplete'):compose(self.s[0],grouped(gg,self.s[0][8:40]),*self.d)


def write_fixture(dest):
    dest=Path(dest);dest.mkdir(parents=True,exist_ok=True)
    s=static_fixture()
    d=tuple((dest/f'dynamic{ext}').read_bytes() for ext in ('.wwir','.wwio','.wwdp'))
    m=compose(*s,*d)
    for name,values in [('static',s),('combined',m)]:
        for ext,data in zip(('.wwir','.wwio','.wwdp'),values):(dest/f'{name}{ext}').write_bytes(data)
    print('COMPOSED graph SHA-256:',sha256(m[0]).hexdigest(),'; static inputs:',len(parse(s[0])[0]),'; dynamic inputs:',len(parse(d[0])[0]))


if __name__=='__main__':
    import sys
    if len(sys.argv)==3 and sys.argv[1]=='--fixture':write_fixture(sys.argv[2])
    else:unittest.main(verbosity=2)
