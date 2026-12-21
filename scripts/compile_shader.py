import ctypes as c
from pathlib import Path
root=Path(__file__).resolve().parents[1]
data=(root/'src'/'Media'/'scale.hlsl').read_bytes()
code,err=c.c_void_p(),c.c_void_p()
fn=c.WinDLL('d3dcompiler_47').D3DCompile
def blob(ptr):
    methods=c.cast(ptr,c.POINTER(c.POINTER(c.c_void_p))).contents
    def invoke(n,t):return c.WINFUNCTYPE(t,c.c_void_p)(methods[n])(ptr)
    return c.string_at(invoke(3,c.c_void_p),invoke(4,c.c_size_t))
hr=fn(data,c.c_size_t(len(data)),None,None,None,b'main',b'ps_3_0',0,0,c.byref(code),c.byref(err))
if err:print(blob(err).decode(errors="replace"))
if hr:raise SystemExit(hr)
(root/'ui'/'scale.ps').write_bytes(blob(code))
