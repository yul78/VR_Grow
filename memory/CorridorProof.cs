// Offline SPZ checks. Compile with MemoryLink's Assets/Core/MemoryData.cs.
// Static CPU reference, no XR runtime, post-processing, or interaction.
using System;
using System.IO;
using System.Threading.Tasks;
using Memory;

public static class CorridorProof {
    const double Scale = .42;
    static byte[] meadow;
    static double Sq(double a) => a*a;
    static byte Encode(double value) {
        double s = value <= .0031308 ? 12.92*value : 1.055*Math.Pow(value,1/2.4)-.055;
        return (byte)Math.Min(255,Math.Round(255*s));
    }
    static double Linear(double s) => s <= .04045 ? s/12.92 : Math.Pow((s+.055)/1.055,2.4);
    static readonly double[] Gamma = Array.ConvertAll(
        System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Range(0,4097)),
        i=>Linear(i/4096.0));
    static void Render(Point[] points,string path,int width,int height,double focal,
                       double eye,double forward,double pitch,double yaw=0) {
        double tilt=pitch*Math.PI/180, sn=Math.Sin(tilt), cs=Math.Cos(tilt);
        double side=yaw*Math.PI/180, sy=Math.Sin(side), cyaw=Math.Cos(side);
        var ids = new int[points.Length];
        var depths = new double[ids.Length];
        for(int i=0;i<ids.Length;i++) {
            ids[i]=i;
            depths[i]=cs*(cyaw*(Scale*points[i].z-forward)+sy*(Scale*points[i].x-eye))-sn*Scale*points[i].y;
        }
        Array.Sort(depths,ids);
        var trans = new double[width*height];
        var floorDepth = new double[trans.Length];
        var rgb = new double[3*trans.Length];
        for(int i=0;i<trans.Length;i++) trans[i]=1;
        var background=meadow==null?null:new double[rgb.Length];
        if(meadow!=null) {
            double c=1/Math.Sqrt(1+Sq(72.0/1310)),s=c*72/1310,r=1/Math.Sqrt(1+Sq(.024));
            for(int k=0;k<trans.Length;k++) {
                double u=(k%width+.5-width*.5)/focal,v=(k/width+.5-height*.5)/focal;
                double down=sn+cs*v, ahead=cs-sn*v;
                if(down<=0)continue;
                double dist=1.55/down;
                double x=eye+dist*(cyaw*u+sy*ahead),z=forward+dist*(cyaw*ahead-sy*u);
                if(z>66 || z< -3 || Math.Abs(x)>85 || dist>=100)continue;
                double theta=Math.Atan2(Math.Abs(x),Math.Max(.0001,z)),extra=Math.Max(0,theta-.57);
                double angle=theta-extra-.30*Math.Abs(Math.Sin(extra/.30)),radius=Math.Sqrt(x*x+z*z);
                x=Math.Sign(x)*radius*Math.Sin(angle);
                double folded=3+Math.Abs(radius*Math.Cos(angle)-3), b=c*1.55-s*folded, f=r*1310/(c*folded+s*1.55);
                double px=853+f*(x-.024*b),py=640+f*(b+.024*x);
                double dx=Math.Max(0,Math.Abs(px-853)-853),dy=Math.Max(0,Math.Abs(py-640)-640);
                double t=Math.Min(1,Math.Max(0,(Math.Sqrt(Sq(dx/1706)+Sq(dy/1280))-.025)/.355));
                if(t>=1)continue;
                int a=(int)Math.Max(0,Math.Min(1705,px-2*Math.Sign(px-853)*dx));
                int h=(int)Math.Max(0,Math.Min(1279,py-2*Math.Sign(py-640)*dy));
                floorDepth[k]=dist;
                for(int j=0;j<3;j++)background[3*k+j]=Linear(meadow[3*(h*1706+a)+j]/255.0)*(1-t*t*(3-2*t));
            }
        }
        var du=new double[3]; var dv=new double[3];
        double footprint=0;
        int large=0;
        for(int i=0;i<ids.Length;i++) {
            double z=depths[i];
            if(z<=.025) continue;
            Point p=points[ids[i]];
            double right=Scale*p.x-eye, ahead=Scale*p.z-forward;
            double u=(cyaw*right-sy*ahead)/z,v=-(Scale*p.y*cs+(cyaw*ahead+sy*right)*sn)/z;
            // MeadowLab's Memory.shader rejects these centers before projecting axes.
            if(meadow!=null && (z>100 || Math.Abs(focal*u)>.8*width || Math.Abs(focal*v)>.8*height))continue;
            double cx=width*.5+focal*u,cy=height*.5+focal*v;
            double x=p.qx,y=p.qy,t=p.qz,w=p.qw;
            double a=0,b=0,c=0;
            for(int j=0;j<3;j++) {
                double dx=j==0?1-2*(y*y+t*t):j==1?2*(x*y-t*w):2*(x*t+y*w);
                double dy=j==0?2*(x*y+t*w):j==1?1-2*(x*x+t*t):2*(y*t-x*w);
                double dz=j==0?2*(x*t-y*w):j==1?2*(y*t+x*w):1-2*(x*x+y*y);
                double s=Scale*focal*(j==0?p.sx:j==1?p.sy:p.sz)/z;
                double az=cyaw*dz+sy*dx;
                double dd=az*cs-dy*sn;
                du[j]=s*(cyaw*dx-sy*dz-u*dd);
                dv[j]=s*(-dy*cs-az*sn-v*dd);
                a+=Sq(du[j]);b+=du[j]*dv[j];c+=Sq(dv[j]);
            }
            double det=a*c-b*b;
            if(det<1e-12)continue;
            double rw=3*Math.Sqrt(a),rh=3*Math.Sqrt(c);
            int x0=Math.Max(0,(int)Math.Floor(cx-rw)),x1=Math.Min(width-1,(int)(cx+rw));
            int y0=Math.Max(0,(int)Math.Floor(cy-rh)),y1=Math.Min(height-1,(int)(cy+rh));
            if(x1<x0||y1<y0)continue;
            // Clipped ellipse bounding boxes, a geometric proxy for overlap.
            // Count off-screen centers too, especially near the eye plane.
            double box=Math.Max(0,Math.Min(width,cx+rw)-Math.Max(0,cx-rw))
                      *Math.Max(0,Math.Min(height,cy+rh)-Math.Max(0,cy-rh));
            footprint+=box;
            if(box>width*height*.1)large++;
            double r=Gamma[(int)(p.r*4096+.5)],g=Gamma[(int)(p.g*4096+.5)],blue=Gamma[(int)(p.b*4096+.5)];
            for(int row=y0;row<=y1;row++) {
                double py=row+.5-cy;
                for(int col=x0;col<=x1;col++) {
                    int k=row*width+col;
                    if(trans[k]<.002 || (floorDepth[k]>0 && z>=floorDepth[k]))continue;
                    double px=col+.5-cx;
                    double d=(c*px*px-2*b*px*py+a*py*py)/det;
                    if(d>9)continue;
                    double weight=trans[k]*p.a*Math.Exp(-.5*d);
                    trans[k]-=weight;
                    rgb[k*3]+=r*weight;rgb[k*3+1]+=g*weight;rgb[k*3+2]+=blue*weight;
                }
            }
        }
        for(int k=0;k<trans.Length;k++)if(floorDepth[k]>0) {
            for(int j=0;j<3;j++)rgb[k*3+j]+=background[k*3+j]*trans[k];
            trans[k]=0;
        }
        var bytes=new byte[rgb.Length];
        for(int i=0;i<rgb.Length;i++)bytes[i]=Encode(rgb[i]);
        int missing=0,area=0;
        for(int j=height/8;j<height*7/8;j++)
            for(int i=width/6;i<width*5/6;i++) {
                area++;
                if(trans[j*width+i]>.5)missing++;
            }
        Console.WriteLine("{0}: central low-coverage pixels {1}/{2}, box area / frame {3:F2}, large boxes {4}",
                          Path.GetFileName(path),missing,area,footprint/(width*height),large);
        using(var f=File.Create(path)) {
            var header=System.Text.Encoding.ASCII.GetBytes("P6\n"+width+" "+height+"\n255\n");
            f.Write(header,0,header.Length); f.Write(bytes,0,bytes.Length);
        }
    }
    public static void Main(string[] args) {
        if(args.Length<2 || args.Length>3 ||
           (args.Length==3 && args[2]!="--move" && args[2]!="--near" && args[2]!="--floor" && args[2]!="--meadow"))
            throw new ArgumentException("scene.spz output-directory [--move|--near|--floor|--meadow]");
        SceneData scene=SceneData.Load(args[0]);
        if(scene.Preview||scene.IgnoredProtection||scene.protectedPoints==null)
            throw new InvalidDataException("Metadata or flags missing");
        Console.WriteLine("MemoryLink decoded {0} splats; flags accepted",scene.points.Length);
        string dir=args[1];
        Directory.CreateDirectory(dir);
        if(args.Length==3 && args[2]=="--meadow") {
            meadow=File.ReadAllBytes(Path.Combine(dir,"ground.rgb"));
            if(meadow.Length!=1706*1280*3)throw new InvalidDataException("Ground size");
            Render(scene.points,Path.Combine(dir,"source.ppm"),1100,825,845,0,0,3.15);
            Render(scene.points,Path.Combine(dir,"turnLeft.ppm"),960,960,480,0,1.5,12,-45);
            args[2]="--near";
        }
        if(args.Length==3 && args[2]=="--floor") {
            Render(scene.points,Path.Combine(dir,"floorA.ppm"),1152,1008,760,-.12,.60,41,-12);
            Render(scene.points,Path.Combine(dir,"floorB.ppm"),1152,1008,760,.12,.78,41,12);
            Render(scene.points,Path.Combine(dir,"laneA.ppm"),1152,1008,950,-.12,.60,12,-5);
            Render(scene.points,Path.Combine(dir,"laneB.ppm"),1152,1008,950,.12,.78,12,5);
            return;
        }
        Render(scene.points,Path.Combine(dir,"front.ppm"),1120,840,830,0,0,12);
        Render(scene.points,Path.Combine(dir,"left.ppm"),1120,840,830,-.30,.15,12);
        Render(scene.points,Path.Combine(dir,"right.ppm"),1120,840,830,.30,.15,12);
        Render(scene.points,Path.Combine(dir,"forward.ppm"),1120,840,830,0,1.0,10);
        if(args.Length==3 && args[2]=="--near") {
            Render(scene.points,Path.Combine(dir,"near.ppm"),960,960,480,0,.85,6);
            Render(scene.points,Path.Combine(dir,"down.ppm"),960,960,480,.1,1.1,38);
            Render(scene.points,Path.Combine(dir,"deep.ppm"),960,960,480,-.28,1.95,2);
            Render(scene.points,Path.Combine(dir,"turn.ppm"),960,960,480,0,1.5,12,45);
            Render(scene.points,Path.Combine(dir,"tilt.ppm"),960,960,480,0,1.05,40,35);
        }
        if(args.Length==3 && args[2]=="--move") {
            // 6 seconds at 24 fps. Move the viewpoint through the original
            // Gaussian cloud, including a short lateral baseline.
            Parallel.For(0,144,new ParallelOptions { MaxDegreeOfParallelism=4 },i=>{
                double t=i/143.0;
                double travel=.5-.5*Math.Cos(t*Math.PI);
                double sway=.29*Math.Sin(2*Math.PI*t)*Math.Sin(Math.PI*t);
                Render(scene.points,Path.Combine(dir,"move"+i.ToString("D3")+".ppm"),
                       960,720,838,sway,1.05*travel,13-4*travel);
            });
        }
    }
}
