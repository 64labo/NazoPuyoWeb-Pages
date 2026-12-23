namespace NazoPuyoWeb.Pages.Models;

public static class PuzzleImport
{
    const string Ips="0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ.-?";
    const string Park="0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ[]";
    static int Index(char c,string alphabet=Ips)
    {
        int i=alphabet.IndexOf(c);if(i<0)throw new FormatException("URLの未対応文字: "+c);return i;
    }
    static int[] Flip(IEnumerable<int> top)
    {
        var a=top.ToArray();if(a.Length!=78)throw new FormatException("盤面サイズ不正");
        return Enumerable.Range(0,13).Reverse().SelectMany(y=>a.Skip(y*6).Take(6)).ToArray();
    }
    static int Data(char v)=>char.ToLowerInvariant(v) switch {
        '1' or 'r'=>1,'2' or 'g'=>2,'3' or 'b'=>3,'4' or 'y'=>4,'5' or 'p'=>5,
        '6' or 'o' or 'j'=>6,'7' or 'w'=>7,'8' or 't' or 'i'=>8,'9' or 'k'=>9,_=>0};
    static int[] IpsBoard(string raw,bool fever)
    {
        if(raw.StartsWith('~')||raw.StartsWith('‾'))
        {
            if(fever)throw new FormatException("Feverで未対応の盤面形式");
            var s=string.Concat(raw[1..].Split('.').Select(r=>r.Length==0?"000000":r.PadRight((r.Length+5)/6*6,'0')));
            s=s[..Math.Min(78,s.Length)].PadLeft(78,'0');
            if(s.Any(c=>!char.IsAsciiLetterOrDigit(c)))throw new FormatException("盤面文字不正");
            return Flip(s.Select(Data));
        }
        if(fever&&raw.Length>39)throw new FormatException("Fever盤面長超過");
        string packed=raw[..Math.Min(39,raw.Length)].PadLeft(39,'0');
        return Flip(packed.SelectMany(c=>{int i=Index(c);return i<64?new[]{i/8,i%8}:new[]{0,0};}));
    }
    static string Cols(int[] c)=>new(c.Select(x=>".rgbyp"[x]).ToArray());
    static string Garbage(int baseCount,int bits)=>"O:"+string.Join(",",Enumerable.Range(0,6).Select(x=>baseCount+((bits>>(5-x))&1)));
    static PuzzleSpec ReadIps(string query,bool fever)
    {
        string[] s=query.Split('_',4);Array.Resize(ref s,4);for(int i=0;i<4;i++)s[i]??="";
        int[] board=IpsBoard(s[0],fever);
        string steps=s[1];int size=fever?3:2;
        if(steps.Length%size!=0||steps.Length==0)throw new FormatException("操作列が不正");
        var tokens=new List<string>();int? cls=null;
        for(int i=0;i<steps.Length;i+=size)
        {
            int a=Index(steps[i]),b=Index(steps[i+1]),c=fever?Index(steps[i+2]):b;
            if(fever&&Math.Max(a,Math.Max(b,c))>63)throw new FormatException("Fever操作値不正");
            cls??=a%2;if(a%2!=cls)break;
            int kind=a/2;if(kind==31)continue;
            if(kind==30){tokens.Add("W:"+c);continue;}
            int x=kind%6+1,y=kind/6+(kind%6==5?0:1);
            if(x==6){tokens.Add(Garbage(y,c));continue;}
            int[] colors=fever?[x,y,b%8,b/8]:[x,y];
            if(colors.Any(v=>v<0||v>5))throw new FormatException("未対応ツモ");
            tokens.Add(Cols(colors));
        }
        if(s[3].Length==0)throw new FormatException("クリア条件がありません");
        var codes=s[3].Take(3).Select(c=>Index(c)).Concat(new[]{0,0,0}).Take(3).ToArray();
        int group=s[2].Length>1?Index(s[2][1]):4;if(group==0)group=4;
        return new(fever?1:0,board,string.Join(" ",tokens),codes[0],codes[1],codes[2],group);
    }
    static Dictionary<string,string> Query(string raw)
    {
        var d=new Dictionary<string,string>();
        foreach(string part in raw.TrimStart('?').Split('&'))
        {
            var s=part.Split('=',2);if(s.Length!=2)continue;
            if(!d.TryAdd(Uri.UnescapeDataString(s[0]),Uri.UnescapeDataString(s[1])))throw new FormatException("重複URL項目");
        }
        return d;
    }
    static PuzzleSpec ReadPon(string raw)
    {
        var d=Query(raw);if(d.GetValueOrDefault("mode","0")!="0")throw new FormatException("Pon!通の問題モードのみ");
        string[] field=d["field"].Split('_',2);
        if(field.Length!=2||!int.TryParse(field[0],out int rule)||rule is <0 or >3)throw new FormatException("Pon!通ルール不正");
        string board;
        if(rule==3)
        {
            var p=field[1].Split('~',2);if(p.Length!=2||p[0].Length>30||p[1].Length>48)throw new FormatException("水中盤面不正");
            board=p[0].PadLeft(30,'.')+p[1].PadRight(48,'.');
        }
        else {if(field[1].Length>78)throw new FormatException("盤面長超過");board=field[1].PadLeft(78,'.');}
        var values=board.Select(c=>c=='o'?6:c=='h'?9:PuzzleSpec.Color(c)).ToArray();
        if(values.Any(v=>v<0))throw new FormatException("Pon!通セル不正");
        string steps=d["steps"];var tokens=new List<string>();
        for(int i=0;i<steps.Length;)
        {
            if(steps[i] is 'R' or 'C'){tokens.Add(steps[i++].ToString());continue;}
            if(i+1>=steps.Length||PuzzleSpec.Color(steps[i])<1||PuzzleSpec.Color(steps[i+1])<1)throw new FormatException("未対応Pon!通操作");
            tokens.Add(steps.Substring(i,2));i+=2;
        }
        var goal=d["goal"].Split('_');
        // Pon2 ordinal: all, nuisance, colored, red, green, blue, yellow, purple.
        int[] clearColors=[0,6,7,1,2,3,4,5];
        int ClearSelector(string value)=>value.Length==1&&value[0] is >= '0' and <= '7'
            ?clearColors[value[0]-'0']:throw new FormatException("Pon!通の全消し対象色が不正");
        if(goal.Length==2&&goal[0]=="")
            return new(3,Flip(values),string.Join(" ",tokens),2,ClearSelector(goal[1]),0,4,rule,false);
        if(goal.Length==4)goal=[..goal,""];
        if(goal.Length!=5||goal[0]!="0"||goal[1]!="0"||goal[3] is not ("0" or "1"))
            throw new FormatException("Pon!通は連鎖数・全消し・複合条件のみ対応");
        bool clear=goal[4]!="";
        return new(3,Flip(values),string.Join(" ",tokens),clear?32:30,clear?ClearSelector(goal[4]):0,int.Parse(goal[2]),4,rule,goal[3]=="1");
    }
    static int Packed(string s,string alphabet)
    {
        int n=0;for(int i=0;i<s.Length;i++)n|=Index(s[i],alphabet)<<(6*i);return n;
    }
    static PuzzleSpec ReadPark(string raw)
    {
        var f=raw.Split('-',2);if(f.Length!=2||f[1].Length!=3)throw new FormatException("ぷよパーク条件不正");
        var b=f[0].Split('_',2);if(b.Length!=2||b[1].Length%2!=0||b[1].Length==0)throw new FormatException("ぷよパーク操作列不正");
        int[] remap=[0,1,2,3,4,5,6,9,8,7];
        var cells=b[0].StartsWith('=')?b[0][1..].Select(c=>c-'0').ToArray():b[0].SelectMany(c=>{int v=Index(c,Park);return new[]{v>>3,v&7};}).ToArray();
        if(cells.Any(c=>c is <0 or >9))throw new FormatException("ぷよパークセル不正");
        cells=Enumerable.Repeat(0,Math.Max(0,78-cells.Length)).Concat(cells.Take(78)).Select(c=>remap[c]).ToArray();
        var tokens=new List<string>();
        for(int i=0;i<b[1].Length;i+=2)
        {
            int v=Packed(b[1].Substring(i,2),Park),n=v&127,k=n/25,a=n/5%5+1,z=n%5+1;
            if(v>>9==7||v>>7!=0||k is not (1 or 2))throw new FormatException("ぷよパークは未配置3個ぷよのみ");
            tokens.Add(k==1?"V:"+Cols([a,0,a,z]):"H:"+Cols([z,0,a,a]));
        }
        int g=Packed(f[1],Park);int[] selectors=[1,2,3,4,5,7,6,0];
        if((g&15)!=1)throw new FormatException("ぷよパークは全消しのみ");
        return new(2,Flip(cells),string.Join(" ",tokens),2,selectors[g>>4&7],g>>7&127);
    }
    public static PuzzleSpec Import(string input)
    {
        if(string.IsNullOrWhiteSpace(input)||input.Length>32768)throw new FormatException("URLが空または長すぎます");
        input=input.Trim();PuzzleSpec p;
        if(input.StartsWith("#p="))return PuzzleSpec.FromFragment(input);
        if(Uri.TryCreate(input,UriKind.Absolute,out var uri)&&uri.Scheme is "https" or "http")
        {
            // The X card link already contains the entire compact puzzle.
            // Decode it locally; do not contact Azure or follow a redirect.
            if(uri.Host=="nazopuyo-card-64labo.azurewebsites.net")
            {
                string cardPath=uri.AbsolutePath;
                if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo.Length!=0||
                    uri.Fragment.Length!=0||!cardPath.StartsWith("/p/v2.",StringComparison.Ordinal))
                    throw new FormatException("画像付き問題URLが不正です");
                return PuzzleSpec.FromFragment("#p="+cardPath[3..]);
            }
            if(uri.Fragment.StartsWith("#p=")) return PuzzleSpec.FromFragment(uri.Fragment);
            string path=uri.AbsolutePath.ToLowerInvariant();
            if(path.EndsWith("/pn.html"))p=ReadIps(Uri.UnescapeDataString(uri.Query.TrimStart('?')),false);
            else if(path.EndsWith("/pfn.html"))p=ReadIps(Uri.UnescapeDataString(uri.Query.TrimStart('?')),true);
            else if(uri.Host=="24ik.github.io"&&path.StartsWith("/pon2/")&&path.Contains("/studio/"))p=ReadPon(uri.Query);
            else if(uri.Host is "puyop.com" or "www.puyop.com" && path.StartsWith("/s/"))p=ReadPark(Uri.UnescapeDataString(uri.AbsolutePath[3..]));
            else throw new FormatException("対応シミュレーターの問題URL（大会ページではstudio URL）を指定");
        }
        else p=ReadIps(Uri.UnescapeDataString(input.TrimStart('?').Split('#',2)[0]),false);
        p.Validate();return p;
    }
}
