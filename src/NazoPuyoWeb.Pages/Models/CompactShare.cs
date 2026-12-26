using System.Globalization;
namespace NazoPuyoWeb.Pages.Models;

// v2 self-contained binary format. All gameplay fields are preserved, and
// source-specific legacy routes have the same interpretation as v1.
// No server-side state or external URL-shortening service is used.
internal static class CompactShare
{
    const string Prefix="#p=v2.";
    const int MaxPayload=8+39+256*8;
    const byte Garbage=250,Wait=251,Rotate=252,Cross=253;
    static string Base64Url(byte[] bytes)=>Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
    // CRC-16/CCITT-FALSE detects accidental corruption/truncation, not authentication.
    internal static ushort Crc(ReadOnlySpan<byte> bytes)
    {
        ushort crc=0xffff;
        foreach(byte b in bytes){
            crc^=(ushort)(b<<8);
            for(int i=0;i<8;i++)crc=(ushort)((crc&0x8000)!=0?(crc<<1)^0x1021:crc<<1);
        }
        return crc;
    }
    static int Pair(int a,int b)=>(a-1)*5+b-1;
    static char Color(int c)=>".rgbyp"[c];
    static bool Fever(int route)=>route is 1 or 5;
    static bool Park(int route)=>route is 2 or 6;
    static FormatException Bad()=>new("短縮共有URLのデータが不正です。");
    public static string Encode(PuzzleSpec spec)
    {
        spec.Validate();
        var tokens=RulePresentation.Tokens(spec);var ops=spec.ParseOperations();
        int flags=spec.Route|(spec.PonRule<<3)|(spec.AtLeast?32:0);
        int code=Array.IndexOf(PuzzleSpec.IpsCodes,spec.Code);
        if(code<0)throw Bad();
        var bytes=new List<byte>{(byte)flags,(byte)(code|(spec.Selector<<5)),(byte)spec.Target,(byte)(spec.GroupSize-1),(byte)(tokens.Length-1)};
        // Trim empty high rows and choose the shorter of packed nibbles and
        // run-length bytes. Board order is exactly the old 78-cell order.
        int n=Array.FindLastIndex(spec.Board,c=>c!=0)+1;
        var packed=new List<byte>();var runs=new List<byte>();
        for(int i=0;i<n;i+=2)packed.Add((byte)(spec.Board[i]|(i+1<n?spec.Board[i+1]<<4:0)));
        for(int i=0;i<n;){
            int len=1,c=spec.Board[i];
            while(i+len<n&&len<16&&spec.Board[i+len]==c)len++;
            runs.Add((byte)(((len-1)<<4)|c));i+=len;
        }
        bool rle=runs.Count<packed.Count;
        bytes.Add((byte)(n|(rle?128:0)));bytes.AddRange(rle?runs:packed);
        for(int i=0;i<tokens.Length;i++){
            var token=tokens[i];var op=ops[i];
            if(token.StartsWith("O:")){
                bytes.Add(Garbage);int mask=0;
                for(int x=0;x<6;x++)if(op[x+1]>0)mask|=1<<x;
                bytes.Add((byte)mask);
                for(int x=0;x<6;x++)if(op[x+1]>0)bytes.Add((byte)op[x+1]);
            }else if(token.StartsWith("W:")){
                bytes.Add(Wait);bytes.Add((byte)int.Parse(token[2..]));
            }else if(token=="R")bytes.Add(Rotate);
            else if(token=="C")bytes.Add(Cross);
            else if(Park(spec.Route)){
                bool horizontal=token[0]=='H';
                int a=PuzzleSpec.Color(token[4]),z=PuzzleSpec.Color(horizontal?token[2]:token[5]);
                bytes.Add((byte)(Pair(a,z)+(horizontal?25:0)));
            }else{
                bytes.Add((byte)Pair(op[1],op[2]));
                if(Fever(spec.Route))bytes.Add((byte)(op[3]*6+op[4]));
            }
        }
        ushort crc=Crc(bytes.ToArray());bytes.Add((byte)(crc>>8));bytes.Add((byte)crc);
        if(bytes.Count>MaxPayload)throw Bad();
        return Prefix+Base64Url(bytes.ToArray());
    }
    public static PuzzleSpec Decode(string raw)
    {
        // Bound allocation before decoding, require canonical unpadded base64url.
        if(!raw.StartsWith(Prefix,StringComparison.Ordinal)||raw.Length>Prefix.Length+(MaxPayload*4+2)/3)throw Bad();
        string s=raw[Prefix.Length..];
        if(s.Length==0||s.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c!='-'&&c!='_'))throw Bad();
        byte[] data;
        try{string b=s.Replace('-','+').Replace('_','/');data=Convert.FromBase64String(b.PadRight((b.Length+3)/4*4,'='));}
        catch(FormatException){throw Bad();}
        if(data.Length is <9 or >MaxPayload||Base64Url(data)!=s)throw Bad();
        int end=data.Length-2,pos=0;
        if(Crc(data.AsSpan(0,end))!=(ushort)((data[end]<<8)|data[end+1]))throw Bad();
        byte Read(){if(pos>=end)throw Bad();return data[pos++];}
        int flag=Read(),packedCode=Read(),target=Read(),group=Read()+1,opCount=Read()+1,boardHead=Read();
        if((flag&192)!=0||((flag&7)>6)||((packedCode&31)>=PuzzleSpec.IpsCodes.Length)||target>63||group>72)throw Bad();
        int route=flag&7,rule=(flag>>3)&3,selector=packedCode>>5,code=PuzzleSpec.IpsCodes[packedCode&31];
        var board=new int[78];int n=boardHead&127;
        if(n>board.Length)throw Bad();
        if((boardHead&128)==0){
            for(int i=0;i<n;i+=2){
                int v=Read(),a=v&15,b=v>>4;
                if(a>9||b>9||(i+1==n&&b!=0))throw Bad();
                board[i]=a;if(i+1<n)board[i+1]=b;
            }
        }else{
            for(int i=0;i<n;){
                int v=Read(),len=(v>>4)+1,c=v&15;
                if(c>9||i+len>n)throw Bad();
                Array.Fill(board,c,i,len);i+=len;
            }
        }
        if(n>0&&board[n-1]==0)throw Bad();
        var tokens=new List<string>();
        for(int i=0;i<opCount;i++){
            int v=Read();
            if(v==Garbage){
                int mask=Read();if(mask>63)throw Bad();
                var counts=new int[6];
                for(int x=0;x<6;x++)if((mask&(1<<x))!=0){
                    counts[x]=Read();if(counts[x] is <1 or >64)throw Bad();
                }
                tokens.Add("O:"+string.Join(",",counts.Select(c=>c.ToString(CultureInfo.InvariantCulture))));
            }else if(v==Wait){
                int wait=Read();if(wait>64)throw Bad();
                tokens.Add("W:"+wait.ToString(CultureInfo.InvariantCulture));
            }else if(v==Rotate)tokens.Add("R");
            else if(v==Cross)tokens.Add("C");
            else if(Park(route)){
                if(v>=50)throw Bad();
                bool horizontal=v>=25;v%=25;
                char a=Color(v/5+1),z=Color(v%5+1);
                tokens.Add(horizontal?$"H:{z}.{a}{a}":$"V:{a}.{a}{z}");
            }else{
                if(v>=25)throw Bad();
                char a=Color(v/5+1),b=Color(v%5+1);
                if(Fever(route)){
                    int q=Read();if(q>=36)throw Bad();
                    tokens.Add(new string([a,b,Color(q/6),Color(q%6)]));
                }else tokens.Add(new string([a,b]));
            }
        }
        if(pos!=end)throw Bad();
        var spec=new PuzzleSpec(route,board,string.Join(" ",tokens),code,selector,target,group,rule,(flag&32)!=0);
        spec.Validate();
        // Reject noncanonical representations (e.g. partial redundant runs).
        if(Encode(spec)!=raw)throw Bad();
        return spec;
    }
}
