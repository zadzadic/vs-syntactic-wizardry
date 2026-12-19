import struct,zlib,math
from pathlib import Path
n=64
raw=bytearray()
for y in range(n):
 raw.append(0)
 for x in range(n):
  a=(x+0.5-n/2)/(n/2); b=(y+0.5-n/2)/(n/2)
  t=math.atan2(b,a); r=math.hypot(a,b)
  edge=.77+.075*math.sin(5*t)+.035*math.cos(9*t)
  alpha=int(255*max(0,min(1,(edge-r)*24)))
  v=int(12*max(0,min(1,(r-.38)*3)))
  raw.extend((v,v,v+int(v*.5),alpha))
def chunk(k,d):return struct.pack('>I',len(d))+k+d+struct.pack('>I',zlib.crc32(k+d)&0xffffffff)
p=Path('assets/syntacticwizardry/textures/block/axialrift.png')
p.parent.mkdir(parents=True,exist_ok=True)
p.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',n,n,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw))+chunk(b'IEND',b''))
