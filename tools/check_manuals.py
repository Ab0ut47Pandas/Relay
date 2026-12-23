from rom_manuals import *
import zlib
def try_file(kv):
 (s,n),v=kv
 f=v['file']
 base=v['platform']
 url='https://archive.org/download/retrokit-manuals/'+base+'/'+base+'-compressed.zip/'+urllib.parse.quote(f)
 try:
  with urllib.request.urlopen(url,timeout=50) as r:
   data=r.read(v['size']+1)
   print(s,n,f,len(data),v['size'],data[:10],zlib.crc32(data)==v['crc'],flush=True)
   if zlib.crc32(data)==v['crc'] and data[:5]==b'%PDF-':(work/(asset((s,n))+'.pdf')).write_bytes(data)
 except Exception as ex:print(s,n,ex)
a=match()
target=['Alleyway','Super Mario World','Sonic The Hedgehog','The Legend of Zelda','The Legend of Zelda - The Minish Cap','R4 - Ridge Racer Type 4','Baseball Stars Color',"Kirby's Dream Land","The Legend of Zelda - Link's Awakening DX"]
with concurrent.futures.ThreadPoolExecutor(2) as p:list(p.map(try_file,[(k,v) for k,v in a.items() if k[1] in target][:11]))
