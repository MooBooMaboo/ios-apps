"""python Tools/denoise.py in.npy out.npy   Cleans a baked lightmap. Needs the oidn package (Intel Open Image Denoise)."""
import sys, numpy as np, oidn
a = np.ascontiguousarray(np.load(sys.argv[1]).astype('f4')); out = np.zeros_like(a); h, w, _ = a.shape
dev = oidn.NewDevice(); oidn.CommitDevice(dev); f = oidn.NewFilter(dev, 'RTLightmap')
oidn.SetSharedFilterImage(f, 'color', a, oidn.FORMAT_FLOAT3, w, h); oidn.SetSharedFilterImage(f, 'output', out, oidn.FORMAT_FLOAT3, w, h)
oidn.CommitFilter(f); oidn.ExecuteFilter(f); print('denoise', oidn.GetDeviceError(dev), float(a.mean()), float(out.mean())); np.save(sys.argv[2], out)
