using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NazoPuyoWeb.Pages.Models;

// Board is bottom-to-top, row major: 6 columns, 13 rows, cells 0..9.
// Match PuyoAi's special editor document, not any source simulator URL.
public record PuzzleSpec(int Route, int[] Board, string Operations, int Code=30,
    int Selector=0, int Target=1, int GroupSize=4, int PonRule=0, bool AtLeast=false)
{
    public static readonly int[] IpsCodes = [2,10,11,12,13,30,31,32,33,40,41,42,43,44,45,52,53];
    public static readonly string[] Routes = ["IPS 通常・特殊", "IPS Fever", "ぷよパーク（3個ぷよ）", "Pon!通"];
    public static readonly string[] PonRules = ["通常", "だいかいてん", "クロスかいてん", "水中"];
    public static readonly string[] Cells = ["空","赤","緑","青","黄","紫","おじゃま","壁","鉄","固"];
    public static PuzzleSpec New(int route=0) => new(route,new int[78],
        route is 1 or 5?"rr..":route is 2 or 6?"H:r.rr":"rr",route is 2 or 6?2:30,0,route is 2 or 6?0:1);
    public PuzzleSpec Copy() => this with {Board=(int[])Board.Clone()};
    public static int Color(char c) => ".rgbyp".IndexOf(c);
    static int[] Colors(string s,int size,bool empty=false)
    {
        var values=s.Select(Color).ToArray();
        if(values.Length!=size||values.Any(c=>c<(empty?0:1)||c>5))
            throw new FormatException("ツモの色指定が不正です。r g b y p（空枠は .）");
        return values;
    }
    public int[][] ParseOperations()
    {
        var tokens=Operations.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        if(tokens.Length is <1 or >256 || Operations.Length>16384) throw new FormatException("操作数は1〜256です。");
        return tokens.Select(token=>{
            if(Route is 0 or 1 or 4 or 5 or 6 && token.StartsWith("O:"))
            {
                var counts=token[2..].Split(',').Select(int.Parse).ToArray();
                if(counts.Length!=6||counts.Any(c=>c is <0 or >64))throw new FormatException("おじゃま投入は6列の0〜64個を指定");
                return new[]{1}.Concat(counts).ToArray();
            }
            if(Route is 0 or 1 or 4 or 5 or 6 && token.StartsWith("W:"))
            {
                if(!int.TryParse(token[2..],out var n)||n is <0 or >64)throw new FormatException("待ち時間は0〜64");
                return new[]{2};
            }
            if(Route>=4 && token is "R" or "C")return new[]{token=="R"?4:5};
            if(Route==3 && token is "R" or "C")
            {
                if(PonRule==0)throw new FormatException("Pon!通 通常は色ペアのみ");
                return new[]{token=="R"?1:2};
            }
            if(Route is 1 or 5)
            {
                var c=Colors(token,4,true);
                if(c[0]==0||c[1]==0)throw new FormatException("Feverは最初の2色が必須");
                return new[]{0}.Concat(c).ToArray();
            }
            if(Route is 2 or 6)
            {
                if(!token.StartsWith("H:")&&!token.StartsWith("V:"))throw new FormatException("ぷよパークはH:またはV:の3個ぷよ");
                var c=Colors(token[2..],4,true);
                if(c[0]==0||c[1]!=0||c[2]==0||c[3]==0||(token[0]=='H'?c[2]!=c[3]:c[0]!=c[2]))
                    throw new FormatException("ぷよパークの3個形状が不正");
                return new[]{3}.Concat(c).ToArray();
            }
            return new[]{0}.Concat(Colors(token,2)).ToArray();
        }).ToArray();
    }
    public void Validate(bool settled=true)
    {
        if(Route is <0 or >6 || Board is null||Board.Length!=78||Board.Any(c=>c is <0 or >9))
            throw new FormatException("盤面またはルールが不正");
        if(Operations is null||PonRule is <0 or >3||Selector is <0 or >7||Target is <0 or >63||GroupSize is <1 or >72)
            throw new FormatException("条件が不正");
        if((Route==0||Route>=4)&&!IpsCodes.Contains(Code)) throw new FormatException("IPSの未対応条件");
        if(Route==1&&(!new[]{2,30,40}.Contains(Code)||GroupSize>63||Board.Any(c=>c>=8)))throw new FormatException("Feverの未対応条件・セル");
        if(Route==2&&(Code!=2||Selector!=0||GroupSize!=4))throw new FormatException("ぷよパークは4連結・全消しのみ");
        if(Route>=4&&PonRule is not (0 or 3))throw new FormatException("通常または水中を指定してください。");
        if(Route==3)
        {
            if(Code is not (2 or 30 or 32)||Code==30&&Selector!=0||Code==2&&(Target!=0||AtLeast)||Code!=2&&(Target is <1 or >19)||GroupSize!=4||Board.Any(c=>c is 7 or 8))
                throw new FormatException("Pon!通は色ペア・連鎖数・全消し・複合条件。壁・鉄は未対応");
            if(settled)
            {
                for(int x=0;x<6;x++)
                {
                    int n=Enumerable.Range(0,13).Count(y=>Board[y*6+x]!=0);
                    int start=PonRule==3?Math.Max(0,8-n):0;
                    for(int y=0;y<13;y++)
                        if((Board[y*6+x]!=0)!=(y>=start&&y<start+n))throw new FormatException("Pon!通の盤面を整地してください");
                }
            }
        }
        _=ParseOperations();
    }
    public string ShareFragment()=>CompactShare.Encode(this);
    public string LegacyShareFragment()
    {
        Validate();
        var canonical=this with {Operations=string.Join(" ",Operations.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries))};
        var json=JsonSerializer.SerializeToUtf8Bytes(canonical,ShareJsonContext.Default.PuzzleSpec);
        string fragment="#p=v1."+Convert.ToBase64String(json).TrimEnd('=').Replace('+','-').Replace('/','_');
        if(fragment.Length>32768)throw new FormatException("共有URLが長すぎます");
        return fragment;
    }
    public static PuzzleSpec FromFragment(string raw)
    {
        if(raw.StartsWith("#p=v2.",StringComparison.Ordinal))return CompactShare.Decode(raw);
        if(!raw.StartsWith("#p=v1.")||raw.Length>32768)throw new FormatException("共有URL形式が不正");
        var b64=raw[6..].Replace('-','+').Replace('_','/');
        b64=b64.PadRight((b64.Length+3)/4*4,'=');
        byte[] rawJson=Convert.FromBase64String(b64);
        using(var doc=JsonDocument.Parse(rawJson,new JsonDocumentOptions {MaxDepth=8}))
        {
            if(doc.RootElement.ValueKind!=JsonValueKind.Object)throw new FormatException("問題データはオブジェクトである必要があります");
            var keys=doc.RootElement.EnumerateObject().Select(p=>p.Name).ToArray();
            string[] required=["Route","Board","Operations","Code","Selector","Target","GroupSize","PonRule","AtLeast"];
            if(keys.Length!=required.Length||!keys.Order().SequenceEqual(required.Order()))
                throw new FormatException("共有URLの項目が不足、重複、または未対応");
        }
        var spec=JsonSerializer.Deserialize(rawJson,ShareJsonContext.Default.PuzzleSpec)??throw new FormatException("空の問題データ");
        spec.Validate();return spec;
    }
}
[JsonSerializable(typeof(PuzzleSpec))]
[JsonSourceGenerationOptions(UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow)]
internal partial class ShareJsonContext:JsonSerializerContext {}
