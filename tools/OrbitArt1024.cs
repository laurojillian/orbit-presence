using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
class OrbitArt {
 static Graphics g;
 static Color col;
 static Color ink=Color.FromArgb(224,243,250);
 static Color Mix(double q) {return Color.FromArgb((int)(12+(col.R-12)*q),(int)(19+(col.G-19)*q),(int)(32+(col.B-32)*q));}
 static void Ball(float x,float y,float r,Color color) {
  using(var b=new SolidBrush(color))g.FillEllipse(b,x-r,y-r,r*2,r*2);
 }
 static void Stroke(Color c,float w,params PointF[] points) {
  using(var p=new Pen(c,w)){p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;g.DrawLines(p,points);}
 }
 static void Ring(double a,int phase) {
  var pts=new PointF[1025];
  for(int i=0;i<=1024;i++){
   double t=Math.PI*2*i/1024, x=73*Math.Cos(t),y=42*Math.Sin(t);
   pts[i]=new PointF((float)(96+Math.Cos(a)*x-Math.Sin(a)*y),(float)(96+Math.Sin(a)*x+Math.Cos(a)*y));
  }
  Stroke(Mix(.32),2,pts);
  for(int i=0;i<368;i++){
   int j=(phase-368+i+1024)%1024;
   Stroke(Mix(.26+.74*i/367),4,pts[j],pts[j+1]);
  }
  PointF n=pts[phase];
  for(int r=12;r>=6;r--) Ball(n.X,n.Y,r,Mix(.06+(12-r)*.045));
  Ball(n.X,n.Y,5.2f,col);
  Ball(n.X,n.Y,2.1f,Color.FromArgb(240,255,255));
 }
 static void Symbol(string key){
  switch(key){
   case "codex":
    Stroke(ink,5,new PointF(84,85),new PointF(73,96),new PointF(84,107));
    Stroke(ink,5,new PointF(108,85),new PointF(119,96),new PointF(108,107));
    Stroke(ink,4,new PointF(100,80),new PointF(92,112));break;
   case "chat":
    using(var p=new GraphicsPath())using(var b=new SolidBrush(ink)){
     p.AddArc(74,80,20,20,180,90);p.AddArc(98,80,20,20,270,90);p.AddArc(98,90,20,20,0,90);
     p.AddLine(91.5f,110,81,116);p.AddLine(81,116,81,109);p.AddArc(74,90,20,20,108,72);p.CloseFigure();g.FillPath(b,p);
    }
    for(int i=0;i<3;i++)Ball(85+11*i,95,3,Color.FromArgb(14,33,49));break;
   case "working":
    for(int i=0;i<5;i++){
     float h=(float)(5+11*(.5+.5*Math.Sin(-i*1.1)));
     Stroke(ink,5,new PointF(76+10*i,96-h),new PointF(76+10*i,96+h));
    }break;
   case "idle":Ball(95,96,19,ink);Ball(104,89,17,Color.FromArgb(18,29,44));break;
   case "waiting":
    Stroke(ink,7,new PointF(89,84),new PointF(89,108));Stroke(ink,7,new PointF(103,84),new PointF(103,108));break;
  }
 }
 static string[] names={"chat","codex","working","waiting","idle"};
 static Color[] colors={Color.FromArgb(73,232,192),Color.FromArgb(118,163,255),Color.FromArgb(90,222,247),Color.FromArgb(255,192,103),Color.FromArgb(176,152,248)};
 static void Main(string[] args){
  Directory.CreateDirectory(args[0]);
  using(var proof=new Bitmap(1280,256))
  using(var pg=Graphics.FromImage(proof)){
   pg.InterpolationMode=InterpolationMode.HighQualityBicubic;pg.PixelOffsetMode=PixelOffsetMode.Half;
   for(int i=0;i<names.Length;i++){
    col=colors[i];
    using(var big=new Bitmap(3072,3072,PixelFormat.Format24bppRgb))
    using(var final=new Bitmap(1024,1024,PixelFormat.Format24bppRgb))
    using(var edge=new ImageAttributes()){
     using(g=Graphics.FromImage(big)){
      g.Clear(Mix(0));g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.Half;
      g.ScaleTransform(16,16);
      for(int r=120;r>=2;r--)Ball(96,96,r,Mix(.22*Math.Pow(1-r/120.0,2)));
      Ring(-.64,0);Ring(.64,512);Symbol(names[i]);
     }
     edge.SetWrapMode(WrapMode.TileFlipXY);
     using(var fg=Graphics.FromImage(final)){
      fg.InterpolationMode=InterpolationMode.HighQualityBicubic;fg.PixelOffsetMode=PixelOffsetMode.Half;
      fg.DrawImage(big,new Rectangle(0,0,1024,1024),0,0,3072,3072,GraphicsUnit.Pixel,edge);
     }
     final.Save(Path.Combine(args[0],names[i]+".png"),ImageFormat.Png);
     pg.DrawImage(final,new Rectangle(256*i,0,256,256),0,0,1024,1024,GraphicsUnit.Pixel,edge);
    }
   }
   proof.Save(args[1],ImageFormat.Png);
  }
 }
}
