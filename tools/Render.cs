// Offline 2D animation renderer. Coordinates are in a 200 by 200 character space.
// The head is a single unmodified transparent texture, rotated at the neck.
// Arms, legs, clothing and basketball are drawn separately at each time step.
using System;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class Render
{
    static DrawingContext g;
    static BitmapSource head;
    const string Ink = "#080709", Tee = "#222124", Gold = "#FFCE51", White = "#FFFDF3";
    static Brush Color(string html) { return (Brush)new BrushConverter().ConvertFromString(html); }
    static Pen Line(string color, double width)
    {
        if (width == 0) return null;
        return new Pen(Color(color),width){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
    }
    static void Path(string data,string fill=null,double stroke=4.3,string line=Ink)
    {
        g.DrawGeometry(fill==null?null:Color(fill),Line(line,stroke),Geometry.Parse(data));
    }
    static void Circle(double x,double y,double r,string fill,double stroke=4)
    {
        g.DrawEllipse(Color(fill),Line(Ink,stroke),new Point(x,y),r,r);
    }
    static void At(double x,double y) { g.PushTransform(new TranslateTransform(x,y)); }
    static void Rotate(double angle,double x=0,double y=0) { g.PushTransform(new RotateTransform(angle,x,y)); }
    static void Scale(double x,double y) { g.PushTransform(new ScaleTransform(x,y)); }
    static void End(int count=1) { while (count-->0) g.Pop(); }
    static void Segment(double x1,double y1,double x2,double y2,double width,string fill)
    {
        var a=new Point(x1,y1);
        var b=new Point(x2,y2);
        g.DrawLine(Line(Ink,width+8),a,b);
        g.DrawLine(Line(fill,width),a,b);
    }

    static void Ball(double x,double y,double d,double compression)
    {
        At(x,y); Scale(1+.09*compression,1-.15*compression); Rotate(-24+68*d);
        Circle(0,0,28,"#DF783B",4.8);
        Path("M-26 0 A26 26 0 0 0 25 9 Q-8 25 -26 0","#B94D23",0);
        Path("M-17 -16 Q-9 -25 2 -23",null,4,"#FFAF65");
        Path("M-27 0 Q0 -4 27 0 M-2 -27 Q5 0 -2 27 M-18 -21 C-6 -12 -6 13 -18 21 M18 -20 C9 -12 9 12 18 20",null,3.6);
        End(3);
    }
    static void Sneaker(double x,double angle)
    {
        At(x,178); Rotate(angle);
        Path("M-17 -8 Q-3 -13 9 -8 L12 -4 Q26 -3 25 8 Q19 15 -17 10 Q-21 5 -17 -8Z",White);
        Path("M-18 4 Q-6 6 25 5 M-1 -8 L-3 -4 M6 -8 L4 -4",null,3.2);
        Path("M-15 -4 L-6 -4 L-9 1 L-16 0Z","#B8B9C4",0);
        End(2);
    }
    static void Legs(double bend)
    {
        double knee=155+5*bend;
        Segment(60,137+6*bend,49-10*bend,knee,26,"#414149");
        Segment(92,139+6*bend,101+11*bend,knee,26,"#414149");
        Sneaker(99,0);
        Sneaker(47,4);
        At(-7*bend,0);
        Path("M35 148 Q40 141 69 145 L61 172 Q42 177 29 171Z","#383840");
        Path("M34 163L46 161L40 149",null,3,"#64646A");
        End();
        At(6*bend,0);
        Path("M82 147 Q96 138 113 148 L117 171 Q105 177 83 172Z","#383840");
        Path("M96 161L108 163L104 154",null,3,"#64646A");
        End();
    }
    static void Body(double bend)
    {
        At(2*bend,9*bend); Rotate(4*bend,70,140);
        At(39,110); Rotate(43*bend);
        Path("M-8 11Q-26 26 -10 32Q-1 36 5 22L8 15Z",Gold);
        Path("M8 -11Q-14 -16 -20 14Q-9 24 6 22L19 3Z",Tee);
        Path("M-13 17L-9 3",null,3,"#454346");
        End(2);
        Torso();
        End(2);
    }
    static void Torso()
    {
        Path("M39 104 C52 95 99 94 108 104 L115 134 Q117 144 102 149 L45 148 Q33 140 39 104Z",Tee);
        Path("M42 130Q74 143 110 133L108 145H46Z","#121214",0);
        Path("M34 101 Q64 91 106 101 L110 115 Q65 107 36 114Z","#101013");
        Path("M48 113L79 124L103 113",null,2.5,"#DBDBD8");
        Circle(79,130,5.5,"#DDDDDF",1.4);
        Path("M40 112 Q46 108 53 113 L60 145H48Z M97 113Q105 108 111 113 L102 144 H91Z","#DADBE0",3.6);
        Path("M36 136Q73 144 111 136L113 149L101 155L78 151L71 147L54 155L35 148Z","#44434B",3.6);
        Circle(54,142,2.3,"#F5F4F6",1.4); Circle(96,142,2.3,"#F5F4F6",1.4);
    }

    static void Draw(int frame)
    {
        double t=frame/24.0, down=10/24.0;
        double q=t<down?t/down:(1-t)/(1-down);
        double d=q*(.34+.66*q);
        double bend=frame==24?0:Math.Pow(Math.Sin(t*Math.PI),2);
        double compress=Math.Max(0,1-Math.Abs(frame-10)/1.6);
        double x=161+2*Math.Sin(2*Math.PI*t), y=126+37*d+4*compress;
        double wrist=Math.Min(1,1.45*d)*21;
        Legs(bend);
        Segment(100+3*bend,114+9*bend,122+3*bend,112+16*bend,20,Tee);
        Body(bend);

        At(5*bend,10*bend);
        Rotate(7*bend,74,101);
        g.DrawImage(head,new Rect(-12,-5,170,127.5));
        End(2);

        if(frame>=6 && frame<=9 || frame>11 && frame<=15)
        {
            At(x+16,y+(frame<=9?-43:33));
            Path("M0 0v9M10 -4v8",null,3.7,"#FFC34E");
            End();
        }
        if(frame==10 || frame==11)
            Path("M126 182l-8 -6 M125 189l-9 1 M191 182l6 -8",null,4,"#FFB028");
        Ball(x,y,d,compress);
        Segment(123+2*bend,110+16*bend,x-16,95+wrist,14,Tee);
        Palm(x-8,94+wrist,4+11*bend);
    }
    static void Palm(double x,double y,double tilt)
    {
        At(x,y); Rotate(tilt);
        Path("M-14 -2Q-3 -13 13 -7Q26 -2 22 6Q20 10 15 6Q10 11 6 6Q-3 4 -9 9Z",Gold);
        Path("M14 2L15 6 M5 2L6 6",null,2.8);
        End(2);
    }

    // Knee, ankle, and shoe pitch from contact through push-off and recovery.
    // Each key is three frames apart. A closed spline keeps velocity continuous
    // at the sprite-sheet seam, including as the heel swings past the hip.
    static readonly double[,] step = {
        { 94,149,100,172,-12 },
        { 91,156, 89,177, -3 },
        { 81,158, 67,178,  0 },
        { 66,154, 46,167, 23 },
        { 54,145, 30,148, 54 },
        { 60,145, 36,137, 65 },
        { 82,143, 58,149, 34 },
        { 98,137, 87,154, -7 }
    };
    static double Joint(int frame,int column)
    {
        int i=frame/3;
        double t=(frame%3)/3.0;
        double a=step[(i+7)%8,column],b=step[i,column];
        double c=step[(i+1)%8,column],d=step[(i+2)%8,column];
        return b+.5*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)));
    }
    static void RunLeg(int frame,bool front,double lift)
    {
        double shift=front?-5:3;
        double kx=Joint(frame,0)+shift, ky=Joint(frame,1);
        double ax=Joint(frame,2)+shift, ay=Joint(frame,3);
        double hx=front?58:87, hy=137+lift;
        string fabric=front?"#43434B":"#2C2C34";
        // Draw both black outlines before their fills so the knee is seamless.
        var hip=new Point(hx,hy);
        var knee=new Point(kx,ky);
        var cuff=new Point(.2*kx+.8*ax,.2*ky+.8*ay-2);
        g.DrawLine(Line(Ink,33),hip,knee);
        g.DrawLine(Line(Ink,31),knee,cuff);
        g.DrawLine(Line(fabric,25),hip,knee);
        g.DrawLine(Line(fabric,23),knee,cuff);
        g.DrawLine(Line(front?"#686870":"#47474D",3),
            new Point(kx-7,ky+3),new Point(kx+2,ky+1));
        At(0,ay-178);
        Sneaker(ax,Joint(frame,4));
        End();
    }
    static void Run(int frame)
    {
        double a=2*Math.PI*frame/24.0;
        double swing=-Math.Cos(a), lift=3.5*Math.Sin(2*a-.35);
        double lean=6+1.8*Math.Cos(a);
        double q=1-Math.Abs(1-frame/12.0);
        double drop=q*(.22+.78*q), squash=Math.Max(0,1-Math.Abs(frame-12)/1.4);
        double bx=161+1.8*Math.Sin(a), by=126+34*drop+3*squash;
        double wrist=95+19*Math.Min(1,drop*1.6);

        RunLeg((frame+12)%24,false,lift);
        RunLeg(frame,true,lift);
        Segment(102,115+lift,122,112+12*drop,20,Tee);
        At(1.5*swing,lift);
        Rotate(lean,70,140);
        Torso();
        End(2);

        // The free arm counter-swings in front of the chest as the near
        // foot trails behind, while the other hand guides a single dribble.
        double elbowX=35+16*swing, elbowY=124+lift+13*swing;
        double fistX=46+28*swing, fistY=123+lift-4*swing;
        Segment(45,112+lift,elbowX,elbowY,17,Tee);
        Segment(elbowX,elbowY,fistX,fistY,15,Tee);

        At(5+1.5*swing,lift);
        Rotate(lean+1.8*Math.Sin(2*a),74,101);
        g.DrawImage(head,new Rect(-12,-5,170,127.5));
        End(2);
        Circle(fistX,fistY,11,Gold);
        At(fistX,fistY); Rotate(-35*swing);
        Path("M-4 -4 Q0 -5 2 -2",null,2.5,"#DC891C");
        End(2);
        Ball(bx,by,drop,squash);
        Segment(123,111+12*drop,bx-16,wrist,14,Tee);
        Palm(bx-8,wrist,5+10*drop);
    }

    [STAThread]
    public static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        head = new BitmapImage(new Uri(System.IO.Path.GetFullPath("assets/kun-head.png")));
        if (Array.IndexOf(args,"--run-only") < 0)
            Sheet("assets/chick.png","build/frames",25,Draw);
        Sheet("assets/run.png","build/runframes",24,Run);
    }
    static void Sheet(string path,string folder,int count,Action<int> draw)
    {
        Directory.CreateDirectory(folder);
        const int side=192;
        var atlas = new WriteableBitmap(side,side*count,96,96,PixelFormats.Pbgra32,null);
        for(int i=0;i<count;i++)
        {
            var visual=new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
            const int aa=4;
            using (g=visual.RenderOpen())
            {
                Scale(aa*side/200.0,aa*side/200.0);
                draw(i%24);
                End();
            }
            var original=new RenderTargetBitmap(side*aa,side*aa,96,96,PixelFormats.Pbgra32);
            original.Render(visual);
            var frame=new TransformedBitmap(original,new ScaleTransform(1d/aa,1d/aa));
            byte[] bytes=new byte[side*side*4];
            frame.CopyPixels(bytes,4*side,0);
            atlas.WritePixels(new Int32Rect(0,i*side,side,side),bytes,side*4,0);
            Write(frame,folder+"/"+i.ToString("D2")+".png");
        }
        Write(atlas,path);
    }
    static void Write(BitmapSource bmp,string filename)
    {
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using (var stream=File.Create(filename)) png.Save(stream);
    }
}
