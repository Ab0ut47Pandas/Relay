from rom_media import *
platforms=dict(GB='gb',GBC='gbc',GBA='gba',NES='nes',SNES='snes',MD='megadrive',MS='mastersystem',GG='gamegear',NGP='ngp',NGC='ngpc',PS='psx')
def manualIndex():
 index=collections.defaultdict(list)
 titles=collections.defaultdict(set)
 for l in (work/'retrokit.dev.txt').read_text('utf8').splitlines():
  if not l.startswith('["'):continue
  try:sys,n,variant,alts,lang,url=json.loads(l.rstrip(','))
  except ValueError:continue
  if sys not in platforms.values():continue
  titles[sys,key(n)].update(alts)
 for s,sys in platforms.items():
  for entry in json.loads((work/(sys+'.json')).read_bytes()):
   f=entry['name']
   m=re.match(r'^(.+) \(([a-z0-9,-]+)\)\.pdf$',f)
   if not m: continue
   title,lang=m.groups()
   langs=lang.split(',')
   rank=100 if 'en' in langs else 90 if any(l.startswith('en-') for l in langs) else 30 if 'ja' in langs else 40
   for n in {title,*titles[sys,key(title)]}:
    score=rank+(5 if n==title else 0)+(2 if len(langs)==1 else 0)
    index[s,key(n)].append((score,dict(archive="retrokit-manuals",platform=sys,file=f,language=lang,size=entry['raw'],crc=entry['crc'])))
 return index
def match():
 index=manualIndex()
 a={}
 for k in group:
  s,n=k
  nameset=names(k)
  if s=='NES' and n=='The Black Bass':nameset.add(key('Black Bass, The (USA)'))
  if s=='NES' and n=='The King of Kings - The Early Years':nameset.add(key('King of Kings'))
  matches=[m for name in nameset for m in index[s,name]]
  if matches:a[k]=max(matches,key=lambda m:m[0])[1]
 return a
def complete():
 matched=match()
 neo={Path(i['file']).stem.lower():k for k,v in group.items() if k[0]=='NEOGEO' for i in v}
 byname={(s,t):k for k in group for s in [k[0]] for t in names(k)}
 sources={ 'SNKNeoGeoMVSManuals':'NEOGEO','megadrivemanuals_202612':'MD','NintendoGameBoyManuals':'GB','NintendoGameBoyColorManuals':'GBC','NintendoGameBoyAdvanceManuals':'GBA','neo-geo-pocket-manuals':'NGC','Game-Manuals-GBA_032023':'GBA'}
 for s,keyword in [('GB','game-boy-usa'),('GBC','game-boy-color'),('GBA','game-boy-advance'),('SNES','super_nintendo')]:
  sources[next(work.glob('ia-kirk*'+keyword+'*.json')).stem[3:]]=s
 for archive,s in sources.items():
  for entry in json.loads((work/('ia-'+archive+'.json')).read_bytes())['files']:
   f=entry['name']
   if not f.lower().endswith('.pdf') or entry['source']!='original' or entry.get('private') or '/' in f:continue
   title=short(f[:-4]);lang='en' if '(USA' in f else 'und'
   if s=='MD':
    m=re.fullmatch(r'(.+?) - Manual \(([A-Za-z, ]+)\)\.pdf',f)
    if not m:continue
    title=m[1];lang=m[2].lower().replace(' ','')
   if s=='NGC':
    title=re.sub('-(english|japanese)$','',title)
    lang='ja' if 'japanese' in f else 'en' if 'english' in f else 'und'
   if 'EN_' in f or '(EN)' in f:lang='en'
   k=neo.get(title.lower()) if s=='NEOGEO' else byname.get((s,key(title)))
   if not k or k in matched and ('en' in matched[k]['language'] or 'en' not in lang):continue
   matched[k]=dict(archive=archive,file=f,language=lang,size=int(entry['size']),crc=int(entry['crc32'],16))
 for k in group:
  s,n=k
  if s!='GBA' or k in matched or not n.startswith(('Double Game! - ','2 Game Pack! - ')):continue
  paired=n.replace('Double Game! - ','2 Games in 1 - ').replace(' & ',' + ')
  manual=matched.get((s,paired))
  if manual:matched[k]=manual
  else:
   path=next(work.glob('ia-kirk*game-boy-advance*.json'))
   for f in json.loads(path.read_bytes())['files']:
    if f['source']=='original' and f['name']==paired+' (USA).pdf':
     matched[k]=dict(archive=path.stem[3:],file=f['name'],language='en',size=int(f['size']),crc=int(f['crc32'],16))
 extra=work/'gb-extra.json'
 if extra.exists():
  for title,v in json.loads(extra.read_bytes()).items():
   v['language']='de' if title in ('Speedy Gonzales','World Cup USA 94') else 'en'
   matched.setdefault(('GB',title),v)
 return matched
def address(v):
 a=v['archive']
 if a=='gb-manuals':return 'https://gbmanuals.blob.core.windows.net/gb-manuals/'+urllib.parse.quote(v['file'])
 sys=v.get('platform')
 return 'https://archive.org/download/'+a+'/'+(sys+'/'+sys+'-compressed.zip/' if sys else '')+urllib.parse.quote(v['file'])
if __name__=='__main__':
 a=complete()
 print(len(a),round(sum(i['size'] for i in a.values())/1e9,2),'GB',sum('en' in i['language'] for i in a.values()),'EN')
 print(collections.Counter(i['archive'] for i in a.values()))
 print(collections.Counter(v['language']for v in a.values() if 'en' not in v['language']))
 for s in systems:
  miss=[n for sys,n in group if sys==s and (sys,n) not in a]
  print(s,len(miss),sum(1 for sys,n in a if sys==s))
  (work/(s+'-missing.txt')).write_text('\n'.join(miss),'utf8')
