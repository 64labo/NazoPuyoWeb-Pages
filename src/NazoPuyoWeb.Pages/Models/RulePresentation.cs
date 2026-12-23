namespace NazoPuyoWeb.Pages.Models;

// Keep the wire-format route and rule values unchanged: older shared URLs retain
// their exact simulator semantics, including the separate Park and Pon! kernels.
public static class RulePresentation
{
    public static readonly string[] Drops = ["ぷよ通ルール", "フィーバールール"];
    public static readonly string[] Boards = ["通常", "水中"];
    public static int Drop(PuzzleSpec p) => p.Route is 1 or 2 or 5 or 6 ? 1 : 0;
    public static int Board(PuzzleSpec p) => (p.Route==3||p.Route>=4)&&p.PonRule==3?1:0;
    // A normal board containing a fixed rotation uses both centre top-out
    // columns throughout the puzzle. This internal engine flag is derived
    // from the operation list and never changes the shared URL's field rule.
    public static int EngineBoardRule(PuzzleSpec p)
        => p.Route>=4&&p.PonRule==0&&Tokens(p).Any(t=>t is "R" or "C") ? 1 : p.PonRule;
    public static bool IsDeathCell(PuzzleSpec p,int x,int y)
        => Board(p)==1 ? y==8&&x is >=0 and <6
         : y==11&&(x==2||x==3&&(Drop(p)==1||p.Route==3&&p.PonRule is 1 or 2||p.Route>=4&&EngineBoardRule(p)==1));
    public static string Format(PuzzleSpec p) => p.Route switch {0=>"IPS",1=>"IPS Fever",2=>"ぷよパーク",3=>"Pon!通",_=>"共通拡張"};
    public static string[] Tokens(PuzzleSpec p) => p.Operations.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
    // Promote only when the user explicitly edits into an unsupported
    // combination. Unmodified imported and existing shared problems keep
    // their original route and wire values.
    public static PuzzleSpec Promote(PuzzleSpec p)
    {
        if(p.Route>=4)return p;
        return p with {
            Route=p.Route switch {1=>5,2=>6,_=>4},PonRule=Board(p)==1?3:0,
            Code=p.Route==3&&p.AtLeast?p.Code+1:p.Code,AtLeast=false
        };
    }
    public static PuzzleSpec Change(PuzzleSpec p,int drop,int board)
    {
        if(drop is <0 or >1||board is <0 or >1)throw new FormatException("ルールが不正です。");
        if(drop==Drop(p)&&board==Board(p))return p;
        var next=Promote(p);int route=drop==0?4:next.Route==6?6:5;
        var tokens=Tokens(next);
        if(next.Route==4&&route==5)tokens=tokens.Select(t=>t.Length==2&&t.All(c=>PuzzleSpec.Color(c)>0)?t+"..":t).ToArray();
        if(next.Route==5&&route==4)tokens=tokens.Select(t=>t.Length==4&&t.EndsWith("..")?t[..2]:t).ToArray();
        next=next with {Route=route,PonRule=board==1?3:0,Operations=string.Join(" ",tokens)};
        if(tokens.Length>0)try{next.ParseOperations();}catch(FormatException){throw new FormatException("切り替え先で使えない組ぷよを操作列から削除してください。");}
        return next;
    }
    public static PuzzleSpec ChangeOperations(PuzzleSpec p,string operations)
    {
        var next=p with {Operations=operations};
        if(Tokens(next).Length==0)return next;
        try{next.ParseOperations();return next;}
        catch(FormatException) when(p.Route<4){
            next=Promote(next);next.ParseOperations();return next;
        }
    }
    public static PuzzleSpec ChangedCell(PuzzleSpec p,int[] board)
    {
        if(p.Route==1&&board.Any(c=>c>=8)||p.Route==3&&board.Any(c=>c is 7 or 8))p=Promote(p);
        return p with {Board=board};
    }
    // Actual slot order is deliberately format-specific.
    public static int[] PieceCells(int route,string token)
    {
        if(route is 2 or 6 && token.Length==6 && token[1]==':')
            return token[2..].Select(PuzzleSpec.Color).ToArray();
        if(route is 1 or 5 && token.Length==4 && token.All(c=>PuzzleSpec.Color(c)>=0))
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
        return a.Length==4 ? (route is 1 or 5&&a.All(c=>c==a[0])?"でかぷよ":$"{a.Count(c=>c>0)}個組") : "操作";
    }
    public static string Token(int route,int[] a,string kind,int[] garbage,int wait)
    {
        char C(int k)=>".rgbyp"[a[k]];
        if(kind=="garbage")return "O:"+string.Join(",",garbage);
        if(kind=="wait")return "W:"+wait;
        if(kind is "R" or "C")return kind;
        if(route is 2 or 6)
        {
            char x=C(0),y=C(2),z=C(3);
            return kind=="V"?$"V:{x}.{x}{z}":$"H:{x}.{y}{y}";
        }
        if(route is 1 or 5)return new string([C(2),C(0),C(3),C(1)]);
        return new string([C(2),C(0)]);
    }
}
