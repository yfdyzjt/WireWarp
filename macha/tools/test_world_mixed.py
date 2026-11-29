# SPDX-License-Identifier: GPL-3.0-only
"""New read-only WLD parser and explicit ordinary-lantern composition tests."""
import tempfile, unittest, struct
from pathlib import Path
from read_world_tiles import load,save_map,Tile
from test_mixed_composition import static_fixture,recorded
from compose_mixed_graph import Part,compose,groups,record_group,read_program
from aot_generate import Node,parse
from aot_fixtures import grouped,nodes

# Construct an independent minimal version-326 tile section, not a copied world.
def small_world():
    typ=425; bits=bytearray((typ+7)//8)
    for i in (42,424):bits[i//8]|=1<<(i%8)
    header_end=24+2+12+2+len(bits)
    header=b'\x01w\x00'+bytes(44)+struct.pack('<ii',3,2)
    # col0: red/blue/green/yellow lantern, empty repeated two cells
    # col1: 16-bit junction and negative frame, one plain wire, last empty
    tiles=bytes([3,15,32,42])+struct.pack('<hh',18,-216)+bytes([64,1,35,5,0,168,1])+struct.pack('<hh',18,0)+bytes([1,8,0])
    # col1 junction header h2=5 (blue and next h3); type low/high 168,1
    offsets=(header_end,header_end+len(header),header_end+len(header)+len(tiles))
    return struct.pack('<i',326)+b'relogic\x02'+bytes(12)+struct.pack('<H3iH',3,*offsets,typ)+bytes(bits)+header+tiles

class WorldTests(unittest.TestCase):
    def test_sparse_world(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/'x.wld';p.write_bytes(small_world());w,h,t,_=load(p)
            self.assertEqual((w,h),(2,3));self.assertEqual(t[(0,0)],Tile(42,18,-216,121))
            self.assertEqual(t[(1,0)],Tile(424,18,0,17));self.assertEqual(t[(1,1)],Tile(0,0,0,32))
            self.assertEqual(len(t),3)
            dest=Path(tmp)/'map.bin';save_map(dest,w,h,t);self.assertEqual(len(dest.read_bytes()),16+3*15)
            with self.assertRaises(FileExistsError):save_map(dest,w,h,t)
    def test_truncation(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/'x.wld';raw=small_world()
            for i in range(len(raw)):
                p.write_bytes(raw[:i])
                with self.assertRaises(ValueError):load(p)
    def test_bad_run(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/'x.wld';raw=bytearray(small_world());raw[-1]=0x80
            p.write_bytes(raw)
            with self.assertRaises(ValueError):load(p)
    def test_explicit_lantern_mode(self):
        s=static_fixture(32);d=recorded();g=parse(s[0]);g[1][0]=Node(36,g[1][0].id,())
        gg=groups(s[1],8);rows=Part.read(*s).maps[1];rows[0]=(*rows[0][:3],36);gg[1]=record_group(rows,'<IiiB')
        static=(grouped([nodes(k) for k in g],s[0][8:40]),grouped(gg,s[0][8:40]))
        with self.assertRaisesRegex(ValueError,'lantern'):compose(*static,*d)
        merged=compose(*static,*d,ordinary_lanterns=True);part=Part.read(*merged[:2]);read_program(merged[2],part,ordinary_lanterns=True)
        with self.assertRaisesRegex(ValueError,'lantern'):read_program(merged[2],part)
        x,y,_=read_program(d[2],Part.read(*d[:2]))[0][0]
        rows[0]=(0,x,y-1,36);gg[1]=record_group(rows,'<IiiB')
        with self.assertRaisesRegex(ValueError,'overlap'):compose(static[0],grouped(gg,s[0][8:40]),*d,ordinary_lanterns=True)
if __name__=='__main__':unittest.main(verbosity=2)
