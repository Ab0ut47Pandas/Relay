from rom_media import *
from PIL import Image
dest=work/'pictures'
dest.mkdir(exist_ok=True)
def get(kv):
 k,candidates=kv
 for _,source,name,url in candidates:
  f=dest/(asset(k)+'.json')
  if f.exists():return json.loads(f.read_bytes())['source']
  try:
   with urllib.request.urlopen(url,timeout=18) as r:
    data=r.read(16000001)
    assert len(data)<16000001 and r.url.startswith('https://')
   im=Image.open(io.BytesIO(data))
   assert im.width*im.height<40000000 and im.width>=80 and im.height>=60 and im.format in ('PNG','JPEG','WEBP')
   im.verify()
   photo=asset(k)+'.'+{'JPEG':'jpg','PNG':'png','WEBP':'webp'}[im.format]
   (dest/photo).write_bytes(data)
   f.write_text(json.dumps(dict(system=k[0],title=k[1],name=name,source=source,file=photo,url=url)),'utf8')
   return source
  except Exception as e:print(k,source,str(e),flush=True)
 return 'failed'
with concurrent.futures.ThreadPoolExecutor(4) as p: print(collections.Counter(p.map(get,arts().items())))
