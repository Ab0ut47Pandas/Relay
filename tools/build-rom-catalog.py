"""Index the prepared local copies. Needs msgpack, RetroArch RDBs and the Libretro box-art filenames."""
from pathlib import Path
import os, sys, json, re, collections, unicodedata, shutil, hashlib
sys.path.insert(0, 'artifacts/pydeps')
from boxindex import systems
import msgpack

root=Path('D:/Games/Relay')
dest=Path(os.environ['LOCALAPPDATA'])/'RelayLibrary'
existing=json.loads(Path('artifacts/pc-games.json').read_text('utf8'))['games']
def norm(s):
    return re.sub(r'[^a-z0-9]','',unicodedata.normalize('NFKD',s).lower())
def short(s):
    return re.split(r'\s+[\(\[]',s)[0].strip()
def article(name):
    return re.sub(r'^(.+?), (The|A|An)(?= - |$)',r'\2 \1',name)
def score(s):
    r=100 if '(USA' in s else 90 if '(World)' in s else 80 if '(Europe' in s else 60
    if '(Rev ' in s:r+=min(9,int((re.findall(r'Rev (\d+)',s) or ['0'])[0]))
    if '(En' in s:r+=1
    if '(Virtual Console' in s:r-=15
    if re.search(r'\((Beta|Sample|Proto|Demo|Kiosk|Pirate)',s):r-=45
    if '(Unl)' in s:r-=20
    return r
def read_rdb(k):
    p=root/'RetroArch-Win64/database/rdb'/(systems[k]+'.rdb')
    u=msgpack.Unpacker(raw=False,unicode_errors='replace');u.feed(p.read_bytes()[16:])
    return [x for x in u if isinstance(x,dict) and x.get('name')]
indices={}
for k in systems:
    db=read_rdb(k)
    crc={x['crc'].hex():x for x in db if x.get('crc')}
    byname={Path(x['rom_name']).stem.lower():x for x in db if x.get('rom_name')}
    path=Path('artifacts/box-index')/(k+'.json')
    boxes=json.loads(path.read_text('utf8')) if path.is_file() else []
    boxes.sort(key=score)
    indices[k]=(crc,byname,{norm(s):s for s in boxes},{norm(short(s)):s for s in boxes})
entries=[];ignored=[]
for g in existing:
    name=g['name'];p=Path(g['path']);sysid=g['system'] if p.suffix!='.ngc' else 'NGC'
    if re.search(r'^\[BIOS\]|Test (Program|Cartridge)|^Game Genie |Cheat Cartridge',name,re.I):ignored.append(name);continue
    original=name
    if sysid=='GG':name=re.sub(r'^\d{3} ','',name)
    crc,byname,exact,bybase=indices[sysid]
    row=crc.get(g['crc']) or byname.get(name.lower(),{})
    dbname=row.get('name','')
    if sysid=='NEOGEO':name=dbname or name
    if sysid=='PS' and name=='Ridge Racer 1':name='R4 - Ridge Racer Type 4 (USA)'
    if sysid=='GG' and dbname and original!=name:name=dbname
    title=article(short(name)) or name
    edition=' · '.join(re.findall(r'\(([^()]+)\)',name))
    if not edition:edition=p.name
    art=exact.get(norm(name)) or exact.get(norm(dbname)) or bybase.get(norm(short(name))) or bybase.get(norm(short(dbname))) or ''
    if name.startswith('Mother 3 (Eng'):rank=130
    elif name.startswith('Mother 3 (Tr'):rank=120
    else:rank=score(name)
    local=''
    if g['art'] and not art:
        local='mi-'+hashlib.sha256(str(p).encode('utf8')).hexdigest()[:24]+'.png'
        if not (dest/'art'/local).exists():shutil.copyfile(g['art'],dest/'art'/local)
    item=dict(file=str(p.relative_to(root/'ROMs')),name=title,system=sysid,edition=edition,rank=rank,box=art,
              genre=row.get('genre') or '',developer=row.get('developer') or row.get('publisher') or '',
              year=row.get('releaseyear') or 0,cover=local)
    entries.append({k:v for k,v in item.items() if v})
entries.sort(key=lambda g:(g['system'],g['name'].casefold(),-g['rank']))
catalog={'folder':str(root/'ROMs'),'emulator':str(root/'RetroArch-Win64/retroarch.exe'),'games':entries}
if (root/'PCSX2/pcsx2-qt.exe').is_file():
    catalog['pcsx2']=str(root/'PCSX2/pcsx2-qt.exe')
if (dest/'rom-library.json').is_file():
    shutil.copyfile(dest/'rom-library.json',dest/'rom-library.json.bak')
tmp=dest/'rom-library.new'
tmp.write_text(json.dumps(catalog,ensure_ascii=False,separators=(',',':')),'utf8')
tmp.replace(dest/'rom-library.json')
print('files',len(entries),'excluded',len(ignored),'with art',sum(bool(g.get('box') or g.get('cover')) for g in entries),'title groups',len(set((g['system'],g['name'].casefold()) for g in entries)))
for k in systems:
    games=[g for g in entries if g['system']==k]
    print(k,len(games),len(set(g['name'].casefold() for g in games)),sum(bool(g.get('box') or g.get('cover')) for g in games),'missing', [g['name'] for g in games if not g.get('box')][:3])
print('ps/neo',[(g['name'],g.get('box')) for g in entries if g['system']=='PS' or g['file'].endswith('mslug.zip')])

