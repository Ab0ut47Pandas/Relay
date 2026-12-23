"""Assemble reviewed art and PDFs into a separate overlay. Never edit the ROMs or the base catalog."""
from rom_manuals import *
import csv, shutil, zlib
from PIL import Image
def create():
 a=complete()
 pictures={}
 for f in (work/'pictures').glob('*.json'):
  r=json.loads(f.read_bytes())
  k=r['system'],r['title']
  if k in missing:
   pictures[k]=(work/'pictures'/r['file'],'Box art' if r['source']=='Named_Boxarts' else 'Title screen',r['url'])
 choices=json.loads((work/'frames.json').read_bytes()) if (work/'frames.json').exists() else {}
 for k in missing-set(pictures):
  choice=choices.get(asset(k))
  if not choice:continue
  pic=work/'captures'/(asset(k)+'-'+str(choice)+'.png')
  with Image.open(pic) as im:
   assert len(im.getcolors(3) or [1,2,3,4])>1,k
  pictures[k]=pic,'Game screen','Local capture'
 data={}
 stage=work/'stage'
 for f in ('art','manuals'):(stage/f).mkdir(parents=True,exist_ok=True)
 with (stage/'ROM media report.csv').open('w',encoding='utf-8-sig',newline='') as file:
  writer=csv.writer(file)
  writer.writerow(['System','Title','Artwork','Image source','Manual name','Languages','Manual source'])
  for k in sorted(group):
   s,n=k
   row={};typ='Existing cover' if k not in missing else 'Library label';source=''
   if k in pictures:
    img,typ,source=pictures[k]
    photo='rom-'+hashlib.sha256(img.read_bytes()).hexdigest()[:24]+img.suffix
    shutil.copyfile(img,stage/'art'/photo)
    row.update(cover=photo,kind=typ)
   v=a.get(k)
   if v:
    v['url']=address(v)
    row.update(manual=v)
    pdf=work/(asset(k)+'.pdf')
    if pdf.exists() and zlib.crc32(pdf.read_bytes())==v['crc']:
     cache=hashlib.sha256(v['url'].encode()).hexdigest()[:24].upper()+'.pdf'
     shutil.copyfile(pdf,stage/'manuals'/cache)
   if row:data[s+'|'+n]=row
   writer.writerow([s,n,typ,source,*([v['file'],v['language'],v['url']] if v else ['Missing','',''])])
 (stage/'rom-media.json').write_text(json.dumps(data,ensure_ascii=False,separators=(',',':')),'utf8')
 print('art',collections.Counter(v[1]for v in pictures.values()),'labels',len(missing-set(pictures)))
 print('labels',sorted(missing-set(pictures)))
 print('manuals',len(a),'English',sum('en' in v['language']for v in a.values()),'missing',len(group)-len(a))
if __name__=='__main__':create()
