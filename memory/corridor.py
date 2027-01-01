"""Build a walkable-front SPZ for a calibrated portrait alley. All processing is local."""
import argparse
import gzip
import hashlib
import json
import math
from pathlib import Path
import struct

import cv2
import numpy as np
import onnxruntime as ort

# onnx-community/depth-anything-v2-small, onnx/model.onnx (Apache-2.0)
MODEL_SHA = 'afb6a5c28f3b6bf1618c6e43f02073ef9dfdc70e937502d51603e57b0a1df10c'
PLAYER_SCALE = .42
HEIGHT = 1.55
FOCAL = 1310.
VX, VY = 598., 390.
WIDTH, LINES = 1280, 1706


def infer(model, bgr, *, landscape=False):
    if hashlib.sha256(model.read_bytes()).hexdigest() != MODEL_SHA:
        raise ValueError('Expected the complete Depth Anything V2 Small ONNX model')
    options = ort.SessionOptions()
    options.intra_op_num_threads = 6
    net = ort.InferenceSession(str(model), sess_options=options, providers=['CPUExecutionProvider'])
    results = []
    for size in ((518, 700), (672, 896)):
        if landscape:
            size = size[::-1]
        rgb = cv2.resize(bgr, size, interpolation=cv2.INTER_AREA)[:, :, ::-1]
        normalized = (rgb/255. - [.485, .456, .406]) / [.229, .224, .225]
        for step in (1, -1):
            pixels = normalized[:, ::step].transpose(2, 0, 1)[None].astype('f')
            raw = net.run(None, {net.get_inputs()[0].name: pixels})[0].squeeze()[:, ::step]
            low, high = np.percentile(raw, [1, 99])
            if not high > low or not np.isfinite(raw).all():
                raise ValueError('Invalid disparity')
            results.append(cv2.resize((raw-low)/(high-low), bgr.shape[1::-1],
                                      interpolation=cv2.INTER_CUBIC))
    return np.mean(results, axis=0).astype('f')


def smooth(t):
    t = np.clip(t, 0, 1)
    return t*t*(3-2*t)


def axis(n, step, before, after):
    # Spend most samples on photographed surfaces, lower density in the surround.
    def tail(span):
        v = [0.]
        while v[-1] < span:
            v.append(v[-1] + step*(1+v[-1]/95.))
        return np.array(v[1:])
    core = np.linspace(0, n-1, round(n/step))
    return np.r_[-tail(before)[::-1], core, n-1+tail(after)].astype('f')


def rays(x, y):
    # Rotate the optical axis down so the measured street vanishing point is level.
    pitch = math.atan((LINES/2-VY)/FOCAL)
    c, s = math.cos(pitch), math.sin(pitch)
    u, v = (x-WIDTH/2)/FOCAL, (y-LINES/2)/FOCAL
    rz = c-s*v
    k = (VX-WIDTH/2)*c/FOCAL
    a = math.sqrt(1+k*k)
    return (u-k*rz)/a, s+c*v, (rz+k*u)/a


def sample(raw, x, y):
    return cv2.remap(raw, x.astype('f'), y.astype('f'), cv2.INTER_LINEAR,
                     borderMode=cv2.BORDER_REPLICATE)


def geometry(x, y, depth, light=False):
    rx, ry, rz = rays(x, y)
    floor = ry/HEIGHT
    # Sample the road centre. Fit the scale and shift of relative inverse depth
    # to a level ground plane; discard outliers at the far end and the threshold.
    rows = np.arange(620, 1520, 4)
    centre = np.median(depth[rows, 564:680], axis=1)
    ground = rays(620., rows)[1]/HEIGHT
    fit = np.polyfit(centre, ground, 1)
    if not .25 < fit[0] < 1:
        raise ValueError('Ground calibration failed')
    ai = np.polyval(fit, sample(depth, x, y))
    # Perspective constraints on the wall bases, with a return at the left doorway.
    left = -rx/1.59
    right = rx/1.39
    entrance = rz/4.20
    walls = np.maximum(np.minimum(left, entrance), right)
    plane = np.maximum(floor, walls)
    interior = smooth((x+120)/125)*smooth((1400-x)/125)*smooth((1850-y)/150)*smooth((y+110)/115)
    # Preserve learned relief on steps, eaves and the buildings beyond the alley.
    road = smooth((floor-walls)*45)
    detail = .65-.51*road
    if light:
        # Keep local relief without the large, noisy slopes at the crop.
        detail *= .15+.85*smooth((.38-plane)/.23)
    residual = np.clip(ai-plane, -.095, .095)
    inv = plane + residual*detail*interior
    horizon = smooth((.15-plane)/.10)
    inv += horizon*interior*(ai-inv)
    # Bright sky and distant backs sit beyond the facades, not on the side walls.
    sky = smooth((.022-sample(depth,x,y))/.022)*smooth((370-y)/120)
    inv = inv*(1-sky) + sky*rz/38
    inv = np.maximum(inv, np.maximum(rz/38, .018))
    z = 1/inv
    xyz = np.stack((rx*z, -ry*z, rz*z), axis=-1)
    return xyz, floor > walls


def surface_color(im, x, y, pos, road):
    # Continue only narrow peripheral regions with material from the photo.
    # Avoid copying signs or creating people. Fade out before unseen rear views.
    xx = np.clip(x, 0, WIDTH-1)
    yy = np.clip(y, 0, LINES-1)
    ext = np.maximum(np.maximum(-x,x-WIDTH+1),0)
    below = np.maximum(y-LINES+1,0)
    outside = np.maximum(ext, np.maximum(below, -y))
    a = smooth(outside/70)[..., None]
    # Project the next strip of brickwork back into the photographed wall,
    # preserving the vanishing point. Keep the red paper on the original only.
    # Reflect in metric depth along the wall, keeping near bricks in proportion.
    strip = 645*(1-681/np.maximum(x-VX,681))
    xx2 = VX+1/(1/552+np.abs(275-np.abs(strip-275))/(552**2))
    yy2 = VY+(y-VY)*(xx2-VX)/np.maximum(x-VX,1)
    wall_base = 535+.98*(xx2-735)
    yy2 = np.where(yy2>wall_base, 2*wall_base-yy2, yy2)
    # The left opening is in shadow. Use dark plaster below the shelf.
    xx2 = np.where(x<0, 4+24*np.sin(ext/95)**2, xx2)
    yy2 = np.where(x<0, 668+59*np.tanh((y-510)/200), yy2)
    xx2 = np.where(ext==0, xx, xx2)
    yy2 = np.where(ext==0, np.abs(y)*.23, yy2)
    paving = np.clip(640+pos[:,:,0]*285,250,1070)
    slab = 1500+190*np.cos(below/270+ext/280)
    paving = np.where(x<0, 24+np.mod(-ext,127), paving)
    slab = np.where(x<0, np.minimum(y,1380), slab)
    paving = np.where(x>=WIDTH, 985+90*np.cos(ext/130), paving)
    slab = np.where(x>=WIDTH, 1300+83*np.sin((y-1300)/100), slab)
    xx2, yy2 = np.where(road,paving,xx2), np.where(road,slab,yy2)
    base = sample(im, xx, yy).astype('f')
    extra = sample(im, xx2, yy2).astype('f')
    # Suppress streaks along the crop and blend into the added materials.
    a = np.maximum(a,smooth(ext/13)[...,None])
    rgb = base*(1-a)+extra*a
    fade = (1-smooth((ext-520)/1080))*(1-smooth((-y-110)/570))*(1-smooth((below-1150)/1000))
    rgb *= (1-.36*smooth(outside/450))[...,None]
    return rgb, fade


def dot(a,b):
    return (a*b).sum(axis=-1)


def splats(pos, step, tangents=None):
    # Diagonalize the two tangent derivatives. Each ellipse follows the actual
    # local surface. Cap long axes at discontinuities to avoid foreground streaks.
    v, u = np.gradient(pos, axis=(0,1)) if tangents is None else tangents
    theta = .5*np.arctan2(2*dot(u,v),dot(u,u)-dot(v,v))
    c,s = np.cos(theta)[...,None],np.sin(theta)[...,None]
    major, minor = c*u+s*v, s*u-c*v
    def unit(p):
        length = np.sqrt(dot(p,p)).clip(1e-8)
        return p/length[...,None], length
    e0, l0 = unit(major)
    e1, l1 = unit(minor)
    e2, _ = unit(np.cross(e0,e1))
    # Keep the frame away from 180 degrees before packing xyz quaternion.
    m = np.stack((e0,e1,e2),axis=-1)
    signs = np.array([[1,1,1],[1,-1,-1],[-1,1,-1],[-1,-1,1]],'f')
    diagonal = np.diagonal(m,axis1=-2,axis2=-1)
    m *= signs[np.argmax(diagonal @ signs.T,axis=-1)][...,None,:]
    w4 = 2*np.sqrt(1+np.trace(m,axis1=-2,axis2=-1))
    q = np.stack((m[...,2,1]-m[...,1,2],m[...,0,2]-m[...,2,0],
                  m[...,1,0]-m[...,0,1]),axis=-1)/w4[...,None]
    # Unity loader reflects the z axis, including the quaternion's axial sign.
    q[...,:2] *= -1
    ceiling = np.sqrt(dot(pos,pos))*step/FOCAL
    l0 = np.minimum(l0,np.maximum(ceiling*10,l1*8))
    l1 = np.minimum(l1,ceiling*6)
    scale = np.stack((l0*.84,l1*.84,l1*.34),axis=-1)/PLAYER_SCALE
    return scale,q


def ground_patch(im, lane=False):
    # Uniform world-space samples. Invert rays() to fetch the photo exactly
    # once for each fixed patch, including the border at the wall bases.
    spacing = .007
    x,z = np.meshgrid(np.arange(-1.62,1.43,spacing,dtype='f'),
                      np.arange(.08,4.65,spacing,dtype='f'))
    x[1::2] += spacing*.5
    # Beyond the foreground, sample more coarsely along depth than across
    # the lane. Cap spacing before the far end to keep coverage on turns.
    scales = np.full(x.shape+(3,),[.0048,.00035,.0048],dtype='f')
    if lane:
        rows = []
        t = float(z[-1,0])
        while t < 31.5:
            dz = min(.24,.013*(t/4.65)**2)
            dx = .009*(t/4.65)
            t += (dz+(rows[-1][2] if rows else spacing))*.5
            rows.append((t,dx,dz))
        strips = [np.arange(-1.62+.5*(i%2)*dx,1.43,dx,dtype='f')
                  for i,(_,dx,_) in enumerate(rows)]
        rz,dx,dz = np.repeat(np.asarray(rows,'f'),list(map(len,strips)),axis=0).T
        x = np.concatenate([x.ravel(),*strips])[:,None]
        z = np.concatenate((z.ravel(),rz))[:,None]
        extra = np.stack((dx*.78,np.full_like(dx,.00045),dz*.76),axis=1)
        scales = np.concatenate((scales.reshape(-1,3),extra))[:,None,:]
    pitch = math.atan((LINES/2-VY)/FOCAL)
    c,s = math.cos(pitch),math.sin(pitch)
    k = (VX-WIDTH/2)*c/FOCAL
    norm = math.sqrt(1+k*k)
    u,rz = (x+k*z)/norm,(z-k*x)/norm
    w = s*HEIGHT+c*rz
    ix = WIDTH/2+FOCAL*u/w
    iy = LINES/2+FOCAL*(c*HEIGHT-s*rz)/w
    p = np.stack((x,np.full_like(x,-HEIGHT),z),axis=-1)
    # Prefilter the texture to avoid subpixel speckle at high-contrast seams.
    tex = cv2.GaussianBlur(im,(0,0),1.35)
    if lane:
        # Match the low-pass footprint of the sampled wall material on
        # receding pavement. A hard texture boundary shimmers in motion.
        mix = smooth((952-np.arange(LINES,dtype='f'))/180)[:,None,None]
        tex = np.rint(tex*(1-mix)+cv2.GaussianBlur(im,(0,0),2.75)*mix).astype('u1')
    parts = [surface_color(tex,ix[i:i+16000],iy[i:i+16000],p[i:i+16000],
                           np.ones_like(x[i:i+16000],dtype=bool)) for i in range(0,len(x),16000)]
    color,alpha = [np.concatenate(a) for a in zip(*parts)]
    return p,color,alpha,scales/PLAYER_SCALE,np.zeros_like(p),np.ones_like(x,dtype=bool)


def build(im, disp, step, light=False, stable=False, lane=False, walls=False):
    xs = axis(WIDTH,step,1600,1600)
    ys = axis(LINES,step,680,2150)
    x,y = np.meshgrid(xs,ys)
    pos,road = geometry(x,y,disp,light)
    if lane or walls:
        # Align the bases of the buildings to the plane without flattening
        # the eaves. Bounds come from rays, not the predicted depth.
        rx,ry,rz = rays(x,y)
        along = rz*HEIGHT/np.maximum(ry,1e-6)
        wall = np.maximum(-rx/1.59,rx/1.39)
        floor = ry/HEIGHT
        blend = smooth((along-3.7)/1.4)*smooth((36-along)/4)
        blend *= smooth((floor/np.maximum(wall,1e-6)-.72)/.27)
        target = np.stack((rx,-ry,rz),axis=-1)/np.maximum(wall,floor).clip(.01)[...,None]
        pos = pos + blend[...,None]*(target-pos)
    color,alpha = surface_color(im,x,y,pos,road)
    protected = ((np.abs(road.astype('f')-cv2.blur(road.astype('f'),(7,7)))>.001) |
                 ((color[...,2]>color[...,1]*1.6)&(color[...,2]>90)) |
                 (pos[...,2]<2.4))
    if light:
        # A Gaussian with 3 sigma along the view axis approaching the near
        # plane can cover the entire view even when its center is far offscreen.
        # Bound all axes in the intended walking area before SPZ quantization.
        # Include turns up to 45 degrees and downward head motion. The
        # horizon stays coarse because those splats are far from the walk.
        margin = pos[...,2]-np.abs(pos[...,0])-np.abs(pos[...,1])*1.1
        limit = .0077+.05*smooth((margin-1.9)/.7)
        limit += .48*smooth((pos[...,2]-6.0)/7)
        # Subdivide sparse patches along the original surface tangents.
        # Clamping a single wide ellipse otherwise leaves a visible grid.
        v,u = np.gradient(pos, axis=(0,1))
        outer = np.maximum.reduce([-x,x-WIDTH,-y,y-LINES])
        density = .5-.14*smooth((outer-160)/650)
        def divisions(tangent):
            length = np.linalg.norm(tangent,axis=-1)
            # Never interpolate across a sky/roof depth discontinuity.
            split = (length<.12)&(limit<.04)
            return np.where(split,np.ceil(length*density/limit),1).clip(1,5).astype('i')
        nx,ny = divisions(u),divisions(v)
        counts = (nx*ny).ravel()
        ids = np.repeat(np.arange(counts.size),counts)
        slot = np.arange(len(ids)) - (np.cumsum(counts)-counts)[ids]
        def gather(a):
            return a.reshape((-1,)+a.shape[2:])[ids]
        nx,ny = gather(nx),gather(ny)
        du,dv = gather(u)/nx[:,None],gather(v)/ny[:,None]
        pos = (gather(pos) + du*(slot%nx+.5-.5*nx)[:,None] +
               dv*(slot//nx+.5-.5*ny)[:,None]).astype('f')
        scale,q = splats(pos,step,(dv.astype('f'),du.astype('f')))
        scale = np.minimum(scale*.775,gather(limit)[:,None]/PLAYER_SCALE)
        color,alpha,protected = gather(color),gather(alpha),gather(protected)
        if walls:
            # The separate Unity mesh writes depth for the pavement. Remove
            # the corresponding splats to avoid two surfaces at the same depth.
            keep = ~gather(road & (along<31.55))
            pos,color,alpha,scale,q,protected = [
                a[keep] for a in (pos,color,alpha,scale,q,protected)]
        elif stable:
            # Keep the outer apron, the door jambs and the distant lane.
            inside = (pos[:,0]>-1.61)&(pos[:,0]<1.415)&(pos[:,2]<4.63)
            if lane:
                inside |= gather((along>=4.5)&(along<31.45))
            keep = ~(gather(road)&inside)
            def merge(a,b):
                return np.concatenate((a[keep],b.reshape((-1,)+a.shape[1:])))
            pos,color,alpha,scale,q,protected = [
                merge(a,b) for a,b in zip((pos,color,alpha,scale,q,protected),ground_patch(im,lane))]
        pos,color,scale,q = [a[:,None,:] for a in (pos,color,scale,q)]
        alpha,protected = alpha[:,None],protected[:,None]
    else:
        scale,q = splats(pos,step)
    valid = (alpha>.018)&(pos[...,2]>.06)
    if not all(np.isfinite(t).all() for t in (pos,color,scale,q)):
        raise ValueError('Invalid splat')
    # Back the roof silhouettes with a coarse sky layer for disocclusion.
    sx,sy = np.meshgrid(np.arange(180,1150,7,dtype='f'),np.arange(-670,300,7,dtype='f'))
    dx,dy,dz = rays(sx,sy)
    back = np.stack((dx/dz, -dy/dz, np.ones_like(dz)),axis=-1)*41
    sky_scale,sky_q = splats(back,7)
    sky_alpha = smooth((sy+670)/560)*smooth((300-sy)/60)
    sky_color = np.broadcast_to(np.median(im[30:120,540:680],axis=(0,1)),back.shape)
    def layers(main,sky):
        return np.concatenate((main[valid],sky.reshape((-1,)+main.shape[2:])))
    n = int(valid.sum()+sx.size)
    if not 0<n<=1000000:
        raise ValueError(f'Point budget exceeded: {n}')
    compressed, flags, meta = encode(layers(pos,back), layers(color,sky_color),
        layers(alpha,sky_alpha), layers(scale,sky_scale), layers(q,sky_q),
        np.r_[protected[valid],np.zeros(sx.size,bool)], [WIDTH,LINES])
    centre = pos[(np.abs(pos[...,0])<.16)&(pos[...,2]>1.8)&(pos[...,2]<5)&(pos[...,1]<-1),1]
    print(n,'points, protected',sum(flags),'road height percentiles',
          np.percentile(-centre,[5,50,95]) if centre.size and not walls else 'external mesh')
    return compressed, flags, meta


def encode(pos, color, alpha, scale, q, protected, image_size):
    n = len(pos)
    if not 0 < n <= 1000000:
        raise ValueError('Point budget exceeded')
    coords = pos/PLAYER_SCALE
    coords[:,2] *= -1
    quant = np.rint(coords*4096).astype('<i4')
    if np.abs(quant).max()>=2**23:
        raise OverflowError('SPZ coordinate')
    def pack(x):
        return np.rint(np.clip(x,0,255)).astype('u1').tobytes()
    blob = (struct.pack('<4sII4B',b'NGSP',2,n,0,12,0,0)
            +quant.view('u1').reshape(-1,4)[:,:3].tobytes()
            +pack(alpha*250)
            +pack((color[:,::-1]/255-.5)*(.15/.282094792)*255+127.5)
            +pack((np.log(scale.clip(5e-5))+10)*16)
            +pack(q*127.5+127.5))
    assert len(blob)==16+19*n
    compressed = gzip.compress(blob, compresslevel=5, mtime=0)

    flags = protected.astype('u1').tobytes()
    sha = lambda b: hashlib.sha256(b).hexdigest()
    meta = dict(format='walk-into-memory.scene',version=1,cameraHeight=HEIGHT,
                imageSize=image_size, edgeFrame=[1,0,0,0,1,0,0,0,1,0,0,0,1,0,1,0,-.05,.05,-.05,.05,1.5,0,0,0],
                wind=dict(ground=HEIGHT/PLAYER_SCALE,up=-1,stillBox=[-.05,.05,-.05,.05],stillDepth=4),
                memoryPair=dict(count=n,spzSha256=sha(compressed),protectionSha256=sha(flags)))
    return compressed, flags, meta


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('photo',type=Path)
    p.add_argument('model',type=Path)
    p.add_argument('output',type=Path)
    p.add_argument('--step',type=float,help='Sampling pitch, default 4 in light mode, 2.22 otherwise')
    p.add_argument('--light',action='store_true',help='Reduce near-field overdraw for PCVR')
    p.add_argument('--stable-floor',action='store_true',help='Use a flat protected pavement in light mode')
    p.add_argument('--full-lane',action='store_true',help='Extend protected pavement to the far wall')
    p.add_argument('--walls',action='store_true',help='Omit ground points for the separate mesh test')
    args = p.parse_args()
    if args.walls and (args.stable_floor or args.full_lane):
        p.error('Choose a mesh or a point floor')
    args.stable_floor |= args.full_lane
    args.light |= args.stable_floor or args.walls
    if args.step is None:
        args.step = 4 if args.light else 2.22
    if args.output.exists() or not 1.8<=args.step<=4:
        p.error('Use a new output directory and a sampling step from 1.8 to 4')
    im = cv2.imdecode(np.fromfile(args.photo,dtype='u1'),cv2.IMREAD_COLOR)
    if im is None or im.shape[:2] != (LINES, WIDTH):
        p.error('Calibration requires the original portrait alley crop')
    data,flags,meta = build(im,infer(args.model,im),args.step,args.light,args.stable_floor,args.full_lane,args.walls)
    # Inherit the destination directory's Windows permissions. Publish SPZ
    # last so a partially written folder won't appear in the player picker.
    args.output.mkdir()
    (args.output/'scene.protect').write_bytes(flags)
    (args.output/'scene.json').write_text(json.dumps(meta),encoding='utf8')
    pending = args.output/'scene.pending'
    pending.write_bytes(data)
    pending.rename(args.output/'scene.spz')
    if not args.walls and (args.output.resolve().parents[1]/'Play.ps1').is_file():
        (args.output/'Start-Alley.cmd').write_text(
            '@echo off\npushd "%~dp0..\\.." || exit /b 1\n'
            'set "check="\nif /I "%~1"=="check" set "check=-CheckOnly"\n'
            'powershell.exe -NoProfile -STA -ExecutionPolicy Bypass '
            '-File ".\\Play.ps1" -Scene "%~dp0scene.spz" %check%\n'
            'set "result=%errorlevel%"\npopd\n'
            'if not "%result%"=="0" pause\nexit /b %result%\n', encoding='ascii')


if __name__=='__main__':
    main()
