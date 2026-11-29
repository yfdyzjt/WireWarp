# SPDX-License-Identifier: GPL-3.0-only
"""Read-only sparse tile extraction for the v326 vanilla WLD section format.

Not a general world loader. No writes to a WLD or TWLD. The latter is not
applied; use only for vanilla tile investigations, never modded-world claims.
"""
import argparse
from collections import Counter
from dataclasses import dataclass
from pathlib import Path
import struct
from hashlib import sha256

@dataclass(frozen=True)
class Tile:
    kind: int
    fx: int
    fy: int
    flags: int
    @property
    def mask(self): return (self.flags >> 3) & 15

class Reader:
    def __init__(self,data): self.data=data;self.p=0;self.end=len(data)
    def take(self,n):
        if n<0 or self.p+n>self.end: raise ValueError('truncated section')
        start=self.p;self.p+=n;return self.data[start:self.p]
    def read(self,fmt):
        values=struct.unpack('<'+fmt,self.take(struct.calcsize('<'+fmt)))
        return values[0] if len(values)==1 else values
    def string(self):
        n=0
        for shift in range(0,35,7):
            b=self.read('B');n|=(b&127)<<shift
            if b<128:return self.take(n).decode('utf-8')
        raise ValueError('bad string length')

def load(path):
    path=Path(path)
    if path.stat().st_size>128*1024*1024: raise ValueError('world too large for private offline audit')
    raw=path.read_bytes();r=Reader(raw)
    version=r.read('i')
    if version!=326 or r.take(8)!=b'relogic\x02': raise ValueError('only WLD version 326 is supported by this offline reader')
    r.take(12);n=r.read('H')
    if not 3<=n<=32: raise ValueError('bad section count')
    offsets=r.read('i'*n)
    if not all(0<=a<b<=len(raw) for a,b in zip(offsets,offsets[1:])): raise ValueError('bad section offsets')
    types=r.read('H');important=r.take((types+7)//8)
    if r.p!=offsets[0]: raise ValueError('bad header boundary')
    r.end=offsets[1];name=r.string();r.string();r.take(44);height,width=r.read('ii')
    if not 0<width<=100000 or not 0<height<=100000 or width*height>40_000_000: raise ValueError('unsupported dimensions')
    r.p=offsets[1];r.end=offsets[2];tiles={}
    for x in range(width):
        y=0
        while y<height:
            h1=r.read('B');h2=r.read('B') if h1&1 else 0;h3=r.read('B') if h2&1 else 0
            if h3&1:r.take(1)
            kind=0;fx=fy=0;flags=0
            if h1&2:
                flags|=1;kind=r.read('H' if h1&32 else 'B')
                if kind>=types: raise ValueError('invalid tile type')
                if important[kind//8]>>(kind%8)&1:fx,fy=r.read('hh')
                else:fx=fy=-1
                if h3&8:r.take(1)
                if kind==144:fy=0 # vanilla loader resets timer state
            if h1&4:
                r.take(1)
                if h3&16:r.take(1)
            if h1&24:r.take(1)
            if h3&64:r.take(1)
            flags|=2 if h3&2 else 0;flags|=4 if h3&4 else 0
            flags|=((h2>>1)&7)<<3;flags|=64 if h3&32 else 0
            run=r.read('B') if h1>>6==1 else r.read('h') if h1>>6>=2 else 0
            if not 0<=run<height-y: raise ValueError('invalid tile run')
            if flags:
                if len(tiles)+run+1>10_000_000:raise ValueError('tile budget')
                tile=Tile(kind,fx,fy,flags)
                for yy in range(y,y+run+1):tiles[x,yy]=tile
            y+=run+1
    if r.p!=r.end:raise ValueError('tile section length mismatch')
    return width,height,tiles,sha256(raw).hexdigest()

def save_map(dest,width,height,tiles):
    with Path(dest).open('xb') as f:
        f.write(struct.pack('<4siii',b'WMT1',width,height,len(tiles)))
        for (x,y),t in tiles.items():f.write(struct.pack('<iiHhhB',x,y,t.kind,t.fx,t.fy,t.flags))

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('world',type=Path);p.add_argument('--map',type=Path);a=p.parse_args()
    w,h,tiles,digest=load(a.world);counts=Counter(t.kind for t in tiles.values() if t.flags&1)
    print(f'Private vanilla tile audit: {w}x{h}, SHA-256 {digest}; occupied or wired/actuated cells={len(tiles)}')
    print('Tile counts:',dict(sorted(counts.items())));print('Wired negative-frame devices:',sum(t.flags&1 and t.mask!=0 and (t.fx<0 or t.fy<0) for t in tiles.values()))
    if a.map:save_map(a.map,w,h,tiles)
if __name__=='__main__':main()
