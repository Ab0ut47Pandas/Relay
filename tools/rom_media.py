"""Build Relay's private ROM media supplement. Keys match the original platform and grouped title."""
from pathlib import Path
import json, re, os, unicodedata, hashlib, collections, urllib.request, urllib.parse, concurrent.futures, time, io, sys
from boxindex import systems
work=Path('artifacts/media')
home=Path(os.environ['LOCALAPPDATA'])/'RelayLibrary'
games=json.loads((home/'rom-library.json').read_bytes())['games']
group=collections.defaultdict(list)
for g in games:group[g['system'],g['name']].append(g)
missing={k for k,v in group.items() if not any(i.get('box') or i.get('cover') for i in v)}
aliases={
 'Hoshi wo Sagasite...':'Hoshi wo Sagashite...',
 'Neo Cherry Master Color - Real Casino Series':'Neo Cherry Master Color - Pocket Casino Series',
 'Spider-Man and Venom - Maximum Carnage':'Spider-Man - Venom - Maximum Carnage',
 'Spider-Man and Venom - Separation Anxiety':'Venom - Spider-Man - Separation Anxiety',
 'Tails\' Adventures':'Tails Adventure',
 'mosyougi':'Syougi No Tatsujin - Master of Shougi','savagere':'Savage Reign',
 'sdodgeb':'Super Dodge Ball','tws96':"Tecmo World Soccer '96",
 'Shadow Dancer':'Shadow Dancer - The Secret of Shinobi',
 'R4 - Ridge Racer Type 4':'Ridge Racer Type 4',
 'Baseball Stars Color':'Baseball Stars Color - Pocket Sports Series',
 'Fatal Fury F-Contact':'Fatal Fury F-Contact - Pocket Fighting Series',
 'King of Fighters R-2':'King of Fighters R-2 - Pocket Fighting Series',
}
def norm(n):
 return re.sub('[^a-z0-9]','',unicodedata.normalize('NFKD',n).lower().replace('&','and'))
def key(n):
 n=re.sub(r'^(.+?), (The|An|A)(?= - |$)',r'\2 \1',n,flags=re.I)
 return norm(n)
def short(n):return re.split(r'\s+[\(\[]',n)[0].strip()
def asset(k):return hashlib.sha256(('|'.join(k)).encode()).hexdigest()[:24]
def names(k):
 s,n=k
 return {key(t) for t in [n,aliases.get(n,n),*[short(i['box']) for i in group[k] if i.get('box')]]}
def arts():
 index=collections.defaultdict(list)
 for s in {k[0] for k in missing}:
  a=work/(('tree-' if s in ('GB','MD') else '')+s+'.dat')
  if not a.exists():a=work/('tree-'+s+'.dat')
  for row in json.loads(a.read_bytes())['tree']:
   p=row['path']
   if not p.lower().endswith('.png'): continue
   kind,name=p.split('/',1)
   if kind not in ('Named_Boxarts','Named_Titles','Named_Snaps'):continue
   value={'Named_Boxarts':100,'Named_Titles':50,'Named_Snaps':30}[kind]
   score=value+ (5 if '(USA' in name else 3 if '(World)' in name else 1 if '(Europe' in name else 0) - (8 if re.search('Beta|Virtual Console|Demo|Proto|Pirate',name) else 0)
   url='https://raw.githubusercontent.com/libretro-thumbnails/'+systems[s].replace(' ','_')+'/master/'+urllib.parse.quote(p)
   for t in {short(name[:-4]),*short(name[:-4]).split(' _ ')}:
    index[s,key(t)].append((score,kind,name,url))
 result={}
 for k in sorted(missing):
  found=sorted({x for n in names(k) for x in index[k[0],n]},reverse=True)
  if found:result[k]=found
 return result
if __name__=='__main__':
 a=arts()
 print(collections.Counter(f[0][1] for f in a.values()))
 for (s,n),f in a.items():
  if f[0][1] =='Named_Boxarts':print(s,n,f[0][1],f[0][2])
 for s in systems:
  print(s,' | '.join(n for sys,n in sorted(missing-set(a)) if s==sys))
