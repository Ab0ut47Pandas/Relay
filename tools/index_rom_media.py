"""Fetch public image names and manual indexes only. No titles, ROMs or personal files are submitted."""
import json, zipfile, io, urllib.request as http
from rom_manuals import work, platforms, missing, systems

class ZipTail(io.BytesIO):
    """Expose absolute offsets in a ZIP64 directory without fetching the whole collection."""
    def __init__(self, data, offset):
        super().__init__(data)
        self.base = offset
    def seek(self, offset, whence=0):
        return self.base + super().seek(offset-self.base if whence==0 else offset,whence)
    def tell(self):
        return self.base + super().tell()

def directory(system):
    url=f'https://archive.org/download/retrokit-manuals/{system}/{system}-compressed.zip'
    with http.urlopen(http.Request(url,headers={'Range':'bytes=-350000'}),timeout=50) as response:
        if response.status!=206:
            raise ValueError('Expected a partial ZIP response')
        start=int(response.getheader('Content-Range').split()[1].split('-')[0])
        with zipfile.ZipFile(ZipTail(response.read(),start)) as z:
            entries=[dict(name=i.filename,raw=i.file_size,crc=i.CRC) for i in z.infolist()]
    return json.dumps(entries).encode()

def build():
    work.mkdir(exist_ok=True,parents=True)
    sources={'retrokit.dev.txt':'https://retrokit.dev/manuals'}
    archives=['SNKNeoGeoMVSManuals','megadrivemanuals_202612','NintendoGameBoyManuals','NintendoGameBoyColorManuals',
              'NintendoGameBoyAdvanceManuals','neo-geo-pocket-manuals','Game-Manuals-GBA_032023',
              'kirklands_manual_labor_-_super_nintendo_-_usa_-_2k_version']
    archives += ['kirklands-manual-labor-nintendo-'+s+'-usa-4k-version' for s in ('game-boy','game-boy-color','game-boy-advance')]
    for archive in archives:
        sources['ia-'+archive+'.json']='https://archive.org/metadata/'+archive
    for s in sorted({k[0] for k in missing}):
        slug=systems[s].replace(' ','_')
        sources['tree-'+s+'.dat']='https://api.github.com/repos/libretro-thumbnails/'+slug+'/git/trees/master?recursive=1'
    for path,url in sources.items():
        if (work/path).exists():continue
        with http.urlopen(url,timeout=50) as r:data=r.read()
        if path.endswith('.dat') and json.loads(data).get('truncated'):raise ValueError(path)
        if path.endswith('.json') and not json.loads(data).get('files'):raise ValueError(path)
        (work/path).write_bytes(data)
    for system in platforms.values():
        path=work/(system+'.json')
        if not path.exists():path.write_bytes(directory(system))

if __name__=='__main__':build()
