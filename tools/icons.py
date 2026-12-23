import urllib.request as http,tarfile,io,json,re
from pathlib import Path
out={}
licenses=[]
for name,version,files in [
('lucide-static','0.468.0','library-big gamepad-2 heart trophy users store settings search plus play chevron-down chevron-left chevron-right chevrons-up-down arrow-up-right refresh-cw download clock-3 hard-drive check circle-check square-arrow-out-up-right x monitor folder-open folder file-plus-2 cpu grid-2x2 layout-grid list list-filter list-filter-plus arrow-down-wide-narrow star ellipsis link-2 link-2-off lock-keyhole cloud cloud-off circle-help circle-alert message-circle user-round user-round-check medal crown calendar-days panels-top-left settings-2 laptop trash-2 image pencil line-chart zap database globe chevron-up book-open layers-3 arrow-up-down corner-down-left rows-3 joystick archive box package-open loader-circle external-link gamepad shield-check copy check-check wrench badge-check monitor-play compass chart-no-axes-column'.split()),
('simple-icons','11.15.0','steam gogdotcom epicgames ea electronicarts ubisoft xbox microsoft microsoftstore minecraft battlenet blizzardentertainment'.split())]:
 url='https://registry.npmjs.org/'+name+'/-/'+name+'-'+version+'.tgz'
 data=tarfile.open(fileobj=io.BytesIO(http.urlopen(url,timeout=20).read()))
 for f in files:
  try:
   svg=data.extractfile('package/icons/'+f+'.svg').read().decode()
   out[f]=re.sub(r'<title>.*?</title>','',svg[svg.index('>',svg.index('<svg'))+1:svg.rindex('</svg>')]).strip().replace('\n','')
  except KeyError: print('missing',f)
 license=next(x for x in data.getnames() if x.lower().startswith('package/license'))
 licenses.append(name+' '+version+'\n'+data.extractfile(license).read().decode())
Path('ui/icons.js').write_text('const vectors='+json.dumps(out)+';',encoding='utf8')
Path('THIRD-PARTY.txt').write_text('\n\n'.join(licenses),encoding='utf8')
