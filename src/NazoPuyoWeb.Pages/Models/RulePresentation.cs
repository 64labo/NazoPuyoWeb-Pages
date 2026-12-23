namespace NazoPuyoWeb.Pages.Models;

// Keep the wire-format route and rule values unchanged: older shared URLs retain
// their exact simulator semantics, including the separate Park and Pon! kernels.
public static class RulePresentation
{
    public static readonly string[] Drops = ["ぷよ通ルール", "フィーバールール"];
    public static readonly string[] Boards = ["通常", "クロス回転", "大回転", "水中"];
    public static int Drop(PuzzleSpec p) => p.Route is 1 or 2 ? 1 : 0;
    public static int Board(PuzzleSpec p) => p.Route==3 ? p.PonRule switch {1=>2,2=>1,_=>p.PonRule} : 0;
    public static bool IsDeathCell(PuzzleSpec p,int x,int y)
        => p.Route==3&&p.PonRule==3 ? y==8&&x is >=0 and <6
         : y==11&&(x==2||x==3&&(Drop(p)==1||p.Route==3&&p.PonRule is 1 or 2));
    public static string Format(PuzzleSpec p) => p.Route switch {0=>"IPS",1=>"IPS Fever",2=>"ぷよパーク（3個組）",_=>"Pon!通"};
    public static string[] Tokens(PuzzleSpec p) => p.Operations.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
    public static PuzzleSpec Change(PuzzleSpec p,int drop,int board)
    {
        if(drop is <0 or >1 || board is <0 or >3 || drop==1&&board!=0)
            throw new FormatException("フィーバーと特殊盤面の組み合わせは未対応です。");
        int route=drop==1?(p.Route==2?2:1):board!=0||p.Route==3?3:0;
        int rule=board switch {1=>2,2=>1,_=>board};
        if(route==p.Route)
        {
            if(route==3&&rule==0&&Tokens(p).Any(t=>t is "R" or "C"))
                throw new FormatException("通常盤面にするには操作列から盤面回転を削除してください。");
            return p with {PonRule=rule};
        }
        var tokens=Tokens(p);
        if(route==1 && p.Route is 0 or 3)
            tokens=tokens.Select(t=>t.Length==2&&t.All(c=>PuzzleSpec.Color(c)>0)?t+"..":t).ToArray();
        if(p.Route==1 && route is 0 or 3)
            tokens=tokens.Select(t=>t.Length==4&&t.EndsWith("..")?t[..2]:t).ToArray();
        int code=p.Route==3?(p.AtLeast?31:30):p.Code;
        bool atLeast=route==3&&code==31;
        if(route==3&&code is not (30 or 31))
            throw new FormatException("特殊盤面では単独の連鎖条件を選んでください。");
        if(route==1&&p.GroupSize>63)throw new FormatException("フィーバーの消去連結数は1〜63です。");
        if(route==1&&code is not (2 or 30 or 40))
            throw new FormatException("フィーバーで対応するクリア条件を選んでください（全消し・連鎖ちょうど・同時色数）。");
        if(route==3&&(p.GroupSize!=4||p.Selector!=0||p.Target is <1 or >19))
            throw new FormatException("特殊盤面は全体・4個消し・1〜19連鎖にしてください。");
        var next=p with {Route=route,PonRule=rule,Operations=string.Join(" ",tokens),Code=route==3?30:code,AtLeast=atLeast};
        if(next.Board.Any(c=>route==1&&c>=8||route==3&&c is 7 or 8))
            throw new FormatException("切り替え先で非対応の壁・鉄・固ぷよを先に取り除いてください。");
        if(tokens.Length>0)
        {
            try {next.ParseOperations();}
            catch(FormatException) {throw new FormatException("切り替え先で使えない操作があります。操作列から削除してください。");}
        }
        return next;
    }

    public static PuzzleSpec ChangeFormat(PuzzleSpec p,int route)
    {
        if(p.Route==route)return p;
        if(Board(p)!=0||(Drop(p)==1?route is not (1 or 2):route is not (0 or 3)))
            throw new FormatException("このルールでは選択できない互換形式です。");
        if(route is 0 or 3)
        {
            if(route==3)
            {
                if(p.Code is not (30 or 31)||p.GroupSize!=4||p.Selector!=0||p.Target is <1 or >19||
                   p.Board.Any(c=>c is 7 or 8))
                    throw new FormatException("Pon!通は単独連鎖・4個消し・壁鉄なしです。条件と盤面を調整してください。");
                var n=p with {Route=3,PonRule=0,Code=30,AtLeast=p.Code==31};
                if(Tokens(p).Length>0)try {n.ParseOperations();}catch(FormatException){throw new FormatException("Pon!通で使えない操作を削除してください。");}
                return n;
            }
            return p with {Route=0,PonRule=0,Code=p.AtLeast?31:30,AtLeast=false};
        }
        // Park uses a different anchor/rotation convention. Never reinterpret
        // a pre-existing sequence as Fever even when a token looks similar.
        if(Tokens(p).Length!=0)throw new FormatException("ぷよパークとIPS Feverの切り替えは、操作列を全削除してから行ってください。");
        if(route==2)
        {
            if(p.Code!=2||p.Selector!=0||p.GroupSize!=4)
                throw new FormatException("ぷよパークは全体の全消し・4個消しを選んでください。");
            return p with {Route=2,PonRule=0};
        }
        if(p.Board.Any(c=>c>=8))throw new FormatException("IPS Feverで非対応の鉄・固ぷよを取り除いてください。");
        return p with {Route=1,PonRule=0};
    }
    // Actual slot order is deliberately format-specific.
    public static int[] PieceCells(int route,string token)
    {
        if(route==2 && token.Length==6 && token[1]==':')
            return token[2..].Select(PuzzleSpec.Color).ToArray();
        if(route==1 && token.Length==4 && token.All(c=>PuzzleSpec.Color(c)>=0))
        {
            var a=token.Select(PuzzleSpec.Color).ToArray();
            return [a[1],a[3],a[0],a[2]];
        }
        if(token.Length==2 && token.All(c=>PuzzleSpec.Color(c)>0))
            return [PuzzleSpec.Color(token[1]),0,PuzzleSpec.Color(token[0]),0];
        return [];
    }
    public static string Label(int route,string token)
    {
        if(token.StartsWith("O:"))return "おじゃま投入";
        if(token.StartsWith("W:"))return "盤面処理";
        if(token=="R")return "大回転";
        if(token=="C")return "クロス回転";
        var a=PieceCells(route,token);
        return a.Length==4 ? (route==1&&a.All(c=>c==a[0])?"でかぷよ":$"{a.Count(c=>c>0)}個組") : "操作";
    }
    public static string Token(int route,int[] a,string kind,int[] garbage,int wait)
    {
        char C(int k)=>".rgbyp"[a[k]];
        if(kind=="garbage")return "O:"+string.Join(",",garbage);
        if(kind=="wait")return "W:"+wait;
        if(kind is "R" or "C")return kind;
        if(route==2)
        {
            char x=C(0),y=C(2),z=C(3);
            return kind=="V"?$"V:{x}.{x}{z}":$"H:{x}.{y}{y}";
        }
        if(route==1)return new string([C(2),C(0),C(3),C(1)]);
        return new string([C(2),C(0)]);
    }
}
