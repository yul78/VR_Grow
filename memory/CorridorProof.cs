// Offline SPZ checks. Compile with MemoryLink's Assets/Core/MemoryData.cs.
// Static CPU reference, no XR runtime, post-processing, or interaction.
using System;
using System.IO;
using System.Threading.Tasks;
using Memory;

public static class CorridorProof {
    const double Scale = .42;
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
        var rgb = new double[3*trans.Length];
        for(int i=0;i<trans.Length;i++) trans[i]=1;
        var du=new double[3]; var dv=new double[3];
        double footprint=0;
        int large=0;
        for(int i=0;i<ids.Length;i++) {
            double z=depths[i];
            if(z<=.025) continue;
            Point p=points[ids[i]];
            double right=Scale*p.x-eye, ahead=Scale*p.z-forward;
            double u=(cyaw*right-sy*ahead)/z,v=-(Scale*p.y*cs+(cyaw*ahead+sy*right)*sn)/z;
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
                    if(trans[k]<.002)continue;
                    double px=col+.5-cx;
                    double d=(c*px*px-2*b*px*py+a*py*py)/det;
                    if(d>9)continue;
                    double weight=trans[k]*p.a*Math.Exp(-.5*d);
                    trans[k]-=weight;
                    rgb[k*3]+=r*weight;rgb[k*3+1]+=g*weight;rgb[k*3+2]+=blue*weight;
                }
            }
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
           (args.Length==3 && args[2]!="--move" && args[2]!="--near" && args[2]!="--floor"))
            throw new ArgumentException("scene.spz output-directory [--move|--near|--floor]");
        SceneData scene=SceneData.Load(args[0]);
        if(scene.Preview||scene.IgnoredProtection||scene.protectedPoints==null)
            throw new InvalidDataException("Metadata or flags missing");
        Console.WriteLine("MemoryLink decoded {0} splats; flags accepted",scene.points.Length);
        string dir=args[1];
        Directory.CreateDirectory(dir);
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
