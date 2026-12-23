"""Collect candidate screens from local cartridges with no audio output, persistence or controller input."""
from rom_media import *
from PIL import Image
import subprocess, ctypes as c
root=Path('D:/Games/Relay')
ra=root/'RetroArch-Win64'
out=(work/'captures').resolve();out.mkdir(exist_ok=True)
cores=dict(GB='gambatte',GBC='gambatte',GBA='mgba',MD='genesis_plus_gx',MS='genesis_plus_gx',NES='fceumm',SNES='snes9x',NEOGEO='fbneo')
todo=[k for k in sorted(missing) if not (work/'pictures'/(asset(k)+'.json')).exists()]
def capture(k):
 p=root/'ROMs'/group[k][0]['file']
 lib=c.CDLL(str(ra/'cores'/(cores[k[0]]+'_libretro.dll')))
 class Game(c.Structure):_fields_=[('path',c.c_char_p),('data',c.c_void_p),('size',c.c_size_t),('meta',c.c_char_p)]
 data=p.read_bytes() if k[0]!='NEOGEO' else b''
 info=Game(str(p).encode(),c.cast(c.c_char_p(data),c.c_void_p) if data else None,len(data),None)
 refs=[];fmt=0;frame=0
 dirs={9:str(ra/'system').encode(),31:str(out).encode()}
 def env(cmd,ptr):
  nonlocal fmt
  if cmd==10:
   fmt=c.c_int.from_address(ptr).value
   return 0<=fmt<=2
  if cmd in dirs:
   c.c_char_p.from_address(ptr).value=dirs[cmd]
   return True
  if cmd==3:
   c.c_bool.from_address(ptr).value=True
   return True
  return False
 def video(ptr,w,h,pitch):
  if not ptr or frame not in (140,300,540,780,1060) or w>2048 or h>2048 or pitch>16384: return
  buf=c.string_at(ptr,pitch*h)
  img=Image.frombytes('RGB',(w,h),buf,'raw',('BGR;15','BGRX','BGR;16')[fmt],pitch,1)
  img.save(out/(asset(k)+'-'+str(frame)+'.png'))
 def setcb(name,fn,*args):
  cb=c.CFUNCTYPE(*args)(fn);refs.append(cb);getattr(lib,'retro_set_'+name)(cb)
 u=c.c_uint;v=c.c_void_p;sz=c.c_size_t
 setcb('environment',env,c.c_bool,u,v)
 setcb('video_refresh',video,None,v,u,u,sz)
 setcb('audio_sample',lambda l,r:None,None,c.c_int16,c.c_int16)
 setcb('audio_sample_batch',lambda p,n:n,sz,v,sz)
 setcb('input_poll',lambda:None,None)
 setcb('input_state',lambda *args:0,c.c_int16,u,u,u,u)
 lib.retro_init()
 lib.retro_load_game.restype=c.c_bool
 if not lib.retro_load_game(c.byref(info)):sys.exit(2)
 for frame in range(1,1061): lib.retro_run()
 lib.retro_unload_game()
 lib.retro_deinit()
def run(i):
 try:
  r=subprocess.run([sys.executable,__file__,str(i)],timeout=16,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,creationflags=subprocess.CREATE_NO_WINDOW)
  if r.returncode or not list(out.glob(asset(todo[i])+'-1*png')):print(i,todo[i],r.returncode,flush=True)
 except Exception as e:print(i,e,flush=True)
if __name__=='__main__':
 if len(sys.argv)>1:capture(todo[int(sys.argv[1])])
 else:
  with concurrent.futures.ThreadPoolExecutor(3) as pool:list(pool.map(run,range(len(todo))))
