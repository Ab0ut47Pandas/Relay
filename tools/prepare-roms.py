from pathlib import Path, PurePosixPath
import zipfile, os, io, sys, time, json, shutil, re, collections
drive=Path("G:/My Drive/ROMS")
root=Path("D:/Games/Relay/ROMs")
staging=Path("D:/Games/Relay/Import")
staging.mkdir(exist_ok=True)
report=Path("artifacts/pc-games.json")
systems={
"Nintendo - Game Boy":"GB","Nintendo - Game Boy Color":"GBC","Nintendo - Game Boy Advance":"GBA",
"Nintendo - Nintendo Entertainment System (Headered)":"NES","Nintendo - Super Nintendo Entertainment System":"SNES"}
extensions={'.nes':'NES','.sfc':'SNES','.smc':'SNES','.gb':'GB','.gbc':'GBC','.gba':'GBA'}
start=time.time()
def emit(*l):
 with open(staging/'progress.txt','a',encoding='utf8') as f:print(time.strftime('%X'),*l,file=f)
 print(*l,flush=True)
def valid(name):
 return name not in ('','.','..') and '/' not in name and '\\' not in name and not re.search('[<>:"|?*]',name) and not name.endswith(('.',' '))
seen={};dupes=[];games=[];issues=[]
def add(sys,name,source,data,archive=False,art=''):
 if not valid(name):raise ValueError('bad filename')
 if archive:
  with zipfile.ZipFile(io.BytesIO(data)) as pack:
   roms=[i for i in pack.infolist() if Path(i.filename).suffix.lower() in extensions and not i.is_dir()]
   if not roms:
    more=[i for i in pack.infolist() if i.filename.lower().endswith('.zip')]
    if len(more)==1 and more[0].file_size<70000000:return add(sys,name,source,pack.read(more[0]),True)
   if len(roms)!=1:raise ValueError('expected 1 ROM, found '+str(len(roms)))
   info=roms[0];ext=Path(info.filename).suffix.lower()
   if not 0<info.file_size<=128*1024**2:raise ValueError('size')
   sys=extensions[ext]
   fingerprint=(sys,info.CRC,info.file_size)
   if fingerprint not in seen:
    data=pack.read(info)
    name=Path(name).stem+ext
 else:
  import zlib
  fingerprint=(sys,zlib.crc32(data),len(data))
 if fingerprint in seen:
  dupes.append([source,name,seen[fingerprint]]);return
 folder=root/sys;folder.mkdir(exist_ok=True)
 path=folder/name
 if path.exists() and path.read_bytes()!=data:path=folder/(path.stem+' ['+format(fingerprint[1],'08x')+']'+path.suffix)
 if not path.exists():
  tmp=path.with_suffix(path.suffix+'.importing')
  tmp.write_bytes(data);tmp.rename(path)
 elif path.read_bytes()!=data:raise ValueError('file conflict')
 seen[fingerprint]=str(path)
 games.append({'system':sys,'name':path.stem,'path':str(path),'from':source,'bytes':len(data),'crc':format(fingerprint[1],'08x'),'art':art})
def save():
 report.write_text(json.dumps({'games':games,'issues':issues,'dupes':dupes},ensure_ascii=False),'utf8')
def attempt(sys,name,source,read,zip=False,art=''):
 try:add(sys,name,source,read(),zip,art)
 except Exception as err:issues.append([source,name,str(err)]);emit('issue',name,err)
emit('Begin')
miyoo=next((Path.home()/'Documents/Backups').glob('*/Desktop/Miyoo*/Roms'))
for directory,sys in [('GG','GG'),('MD','MD'),('MS','MS'),('NGP','NGP'),('PS','PS'),('NEOGEO','NEOGEO'),('FC','NES'),('GB','GB'),('GBA','GBA'),('GBC','GBC'),('SFC','SNES')]:
 for p in sorted((miyoo/directory).iterdir()):
  if p.suffix.lower() not in ['.gba','.gbc','.gb','.gg','.bin','.md','.sms','.ngc','.ngp','.pbp','.zip'] or not p.is_file():continue
  if p.name.lower()=='neogeo.zip':
   (root/'NEOGEO').mkdir(exist_ok=True);bios=root/'NEOGEO'/p.name
   if not bios.exists():shutil.copyfile(p,bios)
   continue
  if p.suffix.lower() in extensions:sys=extensions[p.suffix.lower()]
  img=p.parent/'Imgs'/(p.stem+'.png')
  attempt(sys,p.name,'Miyoo',p.read_bytes,sys!='NEOGEO' and p.suffix.lower()=='.zip',str(img) if img.is_file() else '')
 emit(directory,len(games),'imported so far')
save()
for p in drive.glob('Mother 3*.zip'):
 attempt('GBA',p.name,'Drive',p.read_bytes,True)
emit('Reading Nintendo collection')
with zipfile.ZipFile(drive/'Nintendo - Game Boy.zip') as z:
 for n,i in enumerate(sorted(z.infolist(),key=lambda i:i.header_offset)):
  if i.is_dir():continue
  parts=PurePosixPath(i.filename).parts
  if len(parts)!=2 or parts[0] not in systems or not parts[1].lower().endswith('.zip') or not valid(parts[1]) or not 0<i.file_size<100000000:
   issues.append(['Drive',i.filename,'unexpected entry']);continue
  attempt(systems[parts[0]],parts[1],'Drive',lambda:z.read(i),True)
  if n%200==0:
   emit(n,'of',len(z.infolist()),len(games),'imported',len(dupes),'repeats',round(time.time()-start),'s')
   save()
save()
emit('Done',len(games),'unique',len(dupes),'repeats',len(issues),'issues',collections.Counter(g['system'] for g in games))
