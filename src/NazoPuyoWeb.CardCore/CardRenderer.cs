using System.Buffers.Binary;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using NazoPuyoWeb.Pages.Models;

namespace NazoPuyoWeb.CardCore;

public static class CardRenderer
{
    public const int Width=1200, Height=600;
    static readonly uint[] Colors=[0xFAFCFD,0xF35B58,0x53C479,0x58ADF5,0xF5D449,0xAF72D9,0xD9DCE2,0x663C29,0xCBE4F1,0xABBAC5];
    const uint Ink=0x193449, Accent=0x16756E, Muted=0x527080, White=0xFFFFFF;
    const int GlyphWidth=64,GlyphHeight=72;
    sealed record Glyph(int Advance,byte[] Alpha);
    static readonly Lazy<Dictionary<char,Glyph>> Font=new(LoadGlyphs);
    const int ShapeSize=128;
    static readonly Lazy<byte[]> Shapes=new(()=>{
        using var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("NazoPuyoWeb.CardShapes.gz")??throw new InvalidOperationException("Card shapes missing");
        using var gzip=new GZipStream(source,CompressionMode.Decompress);
        byte[] masks=new byte[16*ShapeSize*ShapeSize];
        gzip.ReadExactly(masks);
        if(gzip.ReadByte()!=-1)throw new InvalidDataException("Invalid shape atlas");
        return masks;
    });
    static Dictionary<char,Glyph> LoadGlyphs()
    {
        using var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("NazoPuyoWeb.CardGlyphs.gz")??throw new InvalidOperationException("Card glyphs missing");
        using var gzip=new GZipStream(source,CompressionMode.Decompress);
        using var read=new BinaryReader(gzip);
        int count=read.ReadInt32();
        if(count is <1 or >1000)throw new InvalidDataException("Invalid glyph count");
        var result=new Dictionary<char,Glyph>();
        for(int i=0;i<count;i++){
            char c=(char)read.ReadUInt16();int advance=read.ReadUInt16();
            byte[] pixels=read.ReadBytes(GlyphWidth*GlyphHeight);
            if(pixels.Length!=GlyphWidth*GlyphHeight||advance>64)throw new InvalidDataException("Invalid glyph");
            result.Add(c,new(advance,pixels));
        }
        return result;
    }

    public static byte[] Render(PuzzleSpec spec)
    {
        spec.Validate();
        var canvas=new Canvas();
        canvas.Rect(0,0,Width,Height,0xEDF4F8);
        canvas.Rect(24,20,1152,560,White,22);
        canvas.Text("盤面",48,28,20,Muted);
        const int bx=44,by=64,cell=39;
        canvas.Rect(bx-3,by-3,6*cell+6,13*cell+6,0x345067,5);
        bool water=RulePresentation.Board(spec)==1;
        for(int y=0;y<13;y++)for(int x=0;x<6;x++){
            int px=bx+x*cell,py=by+(12-y)*cell;
            canvas.Rect(px,py,cell,cell,0xCBDbe4);
            canvas.Rect(px+1,py+1,cell-2,cell-2,y==12?0xE2E8F0u:water&&y<8?0xD9F0FFu:0xFAFCFDu);
            if(RulePresentation.IsDeathCell(spec,x,y)){
                canvas.Line(px+11,py+11,px+28,py+28,2,0xE9B5B5);
                canvas.Line(px+28,py+11,px+11,py+28,2,0xE9B5B5);
            }
        }
        for(int y=0;y<13;y++)for(int x=0;x<6;x++){
            int c=spec.Board[y*6+x];
            if(c==0)continue;
            bool Connected(int dx,int dy)=>c<=5&&y<12&&x+dx is >=0 and <6&&y+dy is >=0 and <12&&spec.Board[(y+dy)*6+x+dx]==c;
            Piece(canvas,c,bx+x*cell,by+(12-y)*cell,cell,Connected(0,1),Connected(1,0),Connected(0,-1),Connected(-1,0));
        }
        const int rx=316;
        canvas.Text("NAZO PUYO / STUDIO",rx,28,23,Accent);
        canvas.Text("謎ぷよ Studio",rx,54,52,Ink);
        string rules=RulePresentation.Drops[RulePresentation.Drop(spec)]+" / "+RulePresentation.Boards[RulePresentation.Board(spec)];
        if(spec.Route==3&&spec.PonRule is 1 or 2)rules+=" / "+PuzzleSpec.PonRules[spec.PonRule];
        canvas.Text(rules,rx,117,27,Muted);
        canvas.Rect(rx,164,830,102,0xEDF7F5,14);
        canvas.Text("クリア条件",rx+18,172,24,Accent);
        string goal=GoalPresentation.Text(spec);
        canvas.TextFit(goal,rx+18,206,38,794,Ink);
        var tokens=RulePresentation.Tokens(spec);
        canvas.Text($"操作列 {tokens.Length} 手　連結数 {spec.GroupSize}",rx,282,27,Ink);
        const int cap=16; bool large=tokens.Length<=4; int columns=large?4:8,tileWidth=large?180:101,tileHeight=large?184:104;
        int shown=Math.Min(cap,tokens.Length);
        for(int i=0;i<shown;i++){
            int x=rx+(i%columns)*tileWidth,y=321+(i/columns)*tileHeight; int sz=large?52:31;
            canvas.Rect(x,y,tileWidth-7,tileHeight-7,0xF2F7FA,9);
            canvas.Text((i+1).ToString(System.Globalization.CultureInfo.InvariantCulture),x+7,y+2,17,Muted);
            var token=tokens[i];
            var cells=RulePresentation.PieceCells(spec.Route,token);
            if(cells.Length==4){
                bool big=spec.Route is 1 or 5&&cells.All(c=>c==cells[0]);
                if(big)canvas.Disc(x+(large?86:47),y+(large?97:57),large?52:30,Colors[cells[0]]);
                else for(int j=0;j<4;j++){
                    if(cells[j]==0)continue;
                    Piece(canvas,cells[j],x+(large?34:15)+(j%2)*sz,y+(large?40:27)+(j/2)*sz,sz,
                        j>=2&&cells[j-2]==cells[j],j%2==0&&cells[j+1]==cells[j],
                        j<2&&cells[j+2]==cells[j],j%2==1&&cells[j-1]==cells[j]);
                }
            }else if(token.StartsWith("O:",StringComparison.Ordinal)){
                var counts=token[2..].Split(',');
                for(int j=0;j<6;j++){int step=large?46:27,xx=x+(large?14:7)+(j%3)*step,yy=y+(large?55:30)+(j/3)*(large?45:28);
                    int radius=large?18:10;canvas.Disc(xx+radius,yy+radius,radius,Colors[6]);canvas.TextFit(counts[j],xx,yy-1,large?25:15,large?40:23,Ink);}
            }else{
                string label=token=="R"?"大回転":token=="C"?"クロス回転":"待ち";
                canvas.TextFit(label,x+6,y+(large?65:36),large?32:20,tileWidth-19,Ink);
                if(token.StartsWith("W:",StringComparison.Ordinal))canvas.Text(token[2..],x+(large?70:34),y+(large?110:63),large?26:16,Muted);
            }
        }
        if(tokens.Length>cap) canvas.Text($"他 {tokens.Length-cap} 手（続きはプレイ画面）",rx,534,23,Muted);
        else canvas.Text("プレイする →",rx,534,29,Accent);
        return canvas.Png();
    }

    static void Piece(Canvas c,int color,int x,int y,int size,bool up=false,bool right=false,bool down=false,bool left=false)
    {
        var col=Colors[color];int mid=size/2;float r=size*.43f;
        if(color<=5){
            int mask=(up?1:0)|(right?2:0)|(down?4:0)|(left?8:0);
            c.Shape(x,y,size,Shapes.Value.AsSpan(mask*ShapeSize*ShapeSize,ShapeSize*ShapeSize),col);
            c.Disc(x+size*.34f,y+size*.28f,size*.105f,White,110);
        }else if(color==6){
            c.Disc(x+mid,y+mid,r,0x96A5AF);c.Disc(x+mid,y+mid,r-2,col);
            c.Disc(x+size*.33f,y+size*.28f,size*.10f,White,160);
        }else{
            uint border=color switch{7=>0x3F241A,8=>0x395C75,_=>0x4B5965};
            c.Rect(x+3,y+3,size-6,size-6,border,5);
            c.Rect(x+5,y+5,size-10,size-10,col,3);
            c.Rect(x+7,y+6,size-14,3,color==7?0xB77953:White,1);
            c.TextFit(color switch{7=>"壁",8=>"鉄",_=>"固"},x+size/4,y+size/7,size/2,size*.64f,color==8?Ink:White);
        }
    }

    sealed class Canvas
    {
        readonly byte[] rgb=new byte[Width*Height*3];
        void Pixel(int x,int y,uint color,int alpha=255)
        {
            if((uint)x>=Width||(uint)y>=Height||alpha<=0)return;
            int p=(y*Width+x)*3;
            for(int k=0;k<3;k++){
                byte channel=(byte)(color>>(16-8*k));
                rgb[p+k]=alpha==255?channel:(byte)((rgb[p+k]*(255-alpha)+channel*alpha+127)/255);
            }
        }
        public void Rect(int x,int y,int w,int h,uint col,int radius=0)
        {
            for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                if(radius>0){int dx=Math.Max(0,Math.Max(radius-i,i-(w-1-radius))),dy=Math.Max(0,Math.Max(radius-j,j-(h-1-radius)));
                    if(dx*dx+dy*dy>radius*radius)continue;}
                Pixel(x+i,y+j,col);
            }
        }
        public void Shape(int x,int y,int size,ReadOnlySpan<byte> alpha,uint color)
        {
            for(int j=0;j<size;j++)for(int i=0;i<size;i++)
                Pixel(x+i,y+j,color,Sample(alpha,ShapeSize,ShapeSize,(i+.5f)*ShapeSize/size-.5f,(j+.5f)*ShapeSize/size-.5f));
        }
        static int Sample(ReadOnlySpan<byte> alpha,int width,int height,float x,float y)
        {
            x=Math.Clamp(x,0,width-1);y=Math.Clamp(y,0,height-1);
            int ix=(int)x,iy=(int)y,jx=Math.Min(ix+1,width-1),jy=Math.Min(iy+1,height-1);
            float fx=x-ix,fy=y-iy;
            return (int)((alpha[iy*width+ix]*(1-fx)+alpha[iy*width+jx]*fx)*(1-fy)+(alpha[jy*width+ix]*(1-fx)+alpha[jy*width+jx]*fx)*fy+.5f);
        }
        public void Disc(float x,float y,float r,uint color,int alpha=255)
        {
            for(int j=(int)Math.Floor(y-r-1);j<y+r+1;j++)for(int i=(int)Math.Floor(x-r-1);i<x+r+1;i++){
                float d=MathF.Sqrt((i+.5f-x)*(i+.5f-x)+(j+.5f-y)*(j+.5f-y));
                int coverage=(int)(Math.Clamp(r+.5f-d,0,1)*alpha);
                Pixel(i,j,color,coverage);
            }
        }
        public void Line(int x1,int y1,int x2,int y2,float r,uint col)
        {
            int n=Math.Max(Math.Abs(x2-x1),Math.Abs(y2-y1));
            for(int i=0;i<=n;i++)Disc(x1+(x2-x1)*i/(float)Math.Max(1,n),y1+(y2-y1)*i/(float)Math.Max(1,n),r,col);
        }
        static Glyph GlyphFor(char c)=>Font.Value.TryGetValue(c,out var glyph)?glyph:throw new InvalidDataException($"Unknown fixed card glyph U+{(int)c:X4}");
        public static float Measure(string s,float size)=>s.Sum(c=>c=='　'?56:GlyphFor(c).Advance)*size/56f;
        public void TextFit(string s,int x,int y,float size,float maxWidth,uint col)
        {
            float width=Measure(s,size);if(width>maxWidth)size*=maxWidth/width;
            Text(s,x,y,size,col);
        }
        public void Text(string s,int x,int y,float size,uint color)
        {
            float scale=size/56f,offset=x;
            foreach(char ch in s){
                // Full-width ASCII whitespace is used in some labels.
                if(ch=='　'){offset+=size;continue;}
                Glyph g=GlyphFor(ch);
                int w=(int)Math.Ceiling(GlyphWidth*scale),h=(int)Math.Ceiling(GlyphHeight*scale);
                for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                    int a=Sample(g.Alpha,GlyphWidth,GlyphHeight,(i+.5f)/scale-.5f,(j+.5f)/scale-.5f);
                    Pixel((int)offset+i,y+j,color,a);
                }
                offset+=g.Advance*scale;
            }
        }
        public byte[] Png()
        {
            using var output=new MemoryStream();
            output.Write(new byte[]{137,80,78,71,13,10,26,10});
            byte[] head=new byte[13];BinaryPrimitives.WriteInt32BigEndian(head,Width);BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4),Height);head[8]=8;head[9]=2;
            WriteChunk(output,"IHDR",head);
            using var compressed=new MemoryStream();
            using(var zip=new ZLibStream(compressed,CompressionLevel.Fastest,true)){
                for(int y=0;y<Height;y++){zip.WriteByte(0);zip.Write(rgb,y*Width*3,Width*3);}
            }
            WriteChunk(output,"IDAT",compressed.ToArray());WriteChunk(output,"IEND",[]);
            return output.ToArray();
        }
        static void WriteChunk(Stream stream,string type,byte[] data)
        {
            Span<byte> n=stackalloc byte[4];BinaryPrimitives.WriteInt32BigEndian(n,data.Length);stream.Write(n);
            byte[] bytes=Encoding.ASCII.GetBytes(type);stream.Write(bytes);stream.Write(data);
            uint crc=0xffffffff;
            void Update(byte b){crc^=b;for(int i=0;i<8;i++)crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0);}
            foreach(byte b in bytes)Update(b);foreach(byte b in data)Update(b);
            BinaryPrimitives.WriteUInt32BigEndian(n,crc^0xffffffff);stream.Write(n);
        }
    }
}
