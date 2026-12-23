import urllib.request,json,concurrent.futures,os
from pathlib import Path
systems={'NES':'Nintendo - Nintendo Entertainment System','GB':'Nintendo - Game Boy','GBC':'Nintendo - Game Boy Color','GBA':'Nintendo - Game Boy Advance','SNES':'Nintendo - Super Nintendo Entertainment System','MS':'Sega - Master System - Mark III','MD':'Sega - Mega Drive - Genesis','GG':'Sega - Game Gear','NGP':'SNK - Neo Geo Pocket','NGC':'SNK - Neo Geo Pocket Color','NEOGEO':'SNK - Neo Geo','PS':'Sony - PlayStation'}
def fetch(k):
 folder=Path('artifacts/box-index')
 folder.mkdir(exist_ok=True)
 target=folder/(k+'.json')
 if target.exists():return k+' cached'
 slug=systems[k].replace(' ','_')
 try:
  url='https://api.github.com/repos/libretro-thumbnails/'+slug+'/git/trees/master?recursive=1'
  data=json.load(urllib.request.urlopen(url,timeout=40))
  result=[x['path'].split('/',1)[1][:-4] for x in data['tree'] if x['path'].startswith('Named_Boxarts/') and x['path'].lower().endswith('.png')]
  target.write_text(json.dumps(result,ensure_ascii=False),'utf8')
  return k+' '+str(len(result))+' truncated: '+str(data['truncated'])
 except Exception as e:return k+' '+str(e)
if __name__=='__main__':
 with concurrent.futures.ThreadPoolExecutor(3) as pool:
  for item in pool.map(fetch,systems):print(item,flush=True)
