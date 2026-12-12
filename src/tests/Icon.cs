using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
class Brand {
    static Color C(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
    static Brush B(string hex){return new SolidColorBrush(C(hex));}
    static LinearGradientBrush G(string a,string b,double angle){return new LinearGradientBrush(C(a),C(b),angle);}
    static byte[] Icon(int size){
        var dv=new DrawingVisual();
        using(var g=dv.RenderOpen()){
            double scale=size/100.0;g.PushTransform(new ScaleTransform(scale,scale));
            var box=Geometry.Parse("M50,1 C77,1 84,2 92,10 C99,17 99,29 99,50 C99,74 98,84 91,91 C83,99 73,99 50,99 C27,99 17,99 9,91 C2,84 1,74 1,50 C1,26 2,17 10,9 C17,2 27,1 50,1 Z");
            g.PushClip(box);
            var bg=G("#2AD4FF","#0549EB",70);bg.GradientStops.Add(new GradientStop(C("#0678FC"),.62));
            g.DrawGeometry(bg,null,box);
            g.DrawEllipse(new RadialGradientBrush(C("#CD7654FF"),C("#006856FF")),null,new Point(82,92),62,63);
            g.DrawEllipse(new RadialGradientBrush(C("#DC76FFFF"),C("#0047ECFF")),null,new Point(2,13),67,66);
            g.DrawGeometry(G("#5CFFFFFF","#00FFFFFF",90),null,Geometry.Parse("M0,0 H100 V22 C54,66 34,29 0,62 Z"));
            g.DrawGeometry(null,new Pen(G("#BEFFFFFF","#28355CD0",88),3.1),box);
            g.PushTransform(new RotateTransform(-32,50,50));
            g.DrawEllipse(null,new Pen(G("#11FFFFFF","#A2C4FFFF",0),2.5),new Point(50,50),46,20);
            g.Pop();
            var arrow=Geometry.Parse("M20,21 Q18,16 24,18 L80,43 Q84,45 79,47 L54,54 L46,80 Q44,84 42,79 Z");
            g.PushTransform(new TranslateTransform(0,3));g.DrawGeometry(B("#550042A7"),null,arrow);g.Pop();
            g.DrawGeometry(G("White","#E8F5FF",80),new Pen(Brushes.White,1),arrow);
            g.DrawGeometry(G("#D3F6FF","#93D9FA",70),null,Geometry.Parse("M22,21 L54,54 L45,79 Q44,82 43,79 Z"));
            var tail=Geometry.Parse("M60,57 L70,54 L83,78 Q85,82 81,81 L56,69 Z");
            g.DrawGeometry(G("#B2FFFF","#53E6CB",30),new Pen(B("#B8FFFFFF"),1),tail);g.Pop();g.Pop();
        }
        var bmp=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bmp.Render(dv);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var stream=new MemoryStream()){png.Save(stream);return stream.ToArray();}
    }
    [STAThread] static void Main(string[] args){
        int[] sizes={16,24,32,40,48,64,96,128,256};
        var frames=new List<byte[]>();foreach(int n in sizes)frames.Add(Icon(n));
        using(var b=new BinaryWriter(File.Create(args[0]))){
            b.Write((ushort)0);b.Write((ushort)1);b.Write((ushort)sizes.Length);int off=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                b.Write((byte)sizes[i]);b.Write((byte)sizes[i]);b.Write((ushort)0);b.Write((ushort)1);b.Write((ushort)32);
                b.Write(frames[i].Length);b.Write(off);off+=frames[i].Length;
            }
            foreach(var png in frames)b.Write(png);
        }
    }
}
