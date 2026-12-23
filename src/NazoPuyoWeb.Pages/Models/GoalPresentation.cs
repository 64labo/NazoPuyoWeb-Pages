namespace NazoPuyoWeb.Pages.Models;

// Shared by the editor and image-link-card server; wire rules are unchanged.
public static class GoalPresentation
{
    public static readonly string[] Selectors=["全体","赤","緑","青","黄","紫","おじゃま","全色"];
    public static readonly IReadOnlyDictionary<int,string> ConditionNames=new Dictionary<int,string>{
        [2]="全消し",[10]="消す色の合計（ちょうど）",[11]="消す色の合計（以上）",
        [12]="消すぷよの合計（ちょうど）",[13]="消すぷよの合計（以上）",
        [30]="連鎖数（ちょうど）",[31]="連鎖数（以上）",[32]="連鎖数（ちょうど）＋全消し",[33]="連鎖数（以上）＋全消し",
        [40]="同時に消す色の数（ちょうど）",[41]="同時に消す色の数（以上）",
        [42]="同時に消すぷよの数（ちょうど）",[43]="同時に消すぷよの数（以上）",
        [44]="同時に消す箇所の数（ちょうど）",[45]="同時に消す箇所の数（以上）",
        [52]="1つながりで消す個数（ちょうど）",[53]="1つながりで消す個数（以上）"};
    public static int DisplayCode(PuzzleSpec spec)=>spec.Route==3&&spec.AtLeast?spec.Code+1:spec.Code;
    public static bool UsesSelector(PuzzleSpec spec)=>spec.Route!=2&&UsesSelector(DisplayCode(spec));
    public static bool UsesSelector(int displayCode)=>displayCode is not (10 or 11 or 30 or 31 or 40 or 41);

    static string Subject(int selector)=>selector switch {
        0=>"ぷよ",7=>"色ぷよ",_=>Selectors[selector]+"ぷよ"};
    static string Quantity(int n,string unit,bool atLeast)=>atLeast?$"{n}{unit}以上":$"ちょうど{n}{unit}";
    static string ClearText(int selector)=>selector==0?"全消しする":$"{Subject(selector)}をすべて消す";

    public static string Text(PuzzleSpec spec)
    {
        int code=DisplayCode(spec);
        string subject=Subject(spec.Selector);
        bool atLeast=(code&1)!=0;
        string Count(string unit)=>Quantity(spec.Target,unit,atLeast);
        return code switch {
            2=>ClearText(spec.Selector),
            10 or 11=>$"合計で{Count("色")}のぷよを消す",
            12 or 13=>$"{subject}を合計で{Count("個")}消す",
            30 or 31=>$"{Count("連鎖")}する",
            32 or 33=>$"{Count("連鎖")}して{ClearText(spec.Selector)}",
            40 or 41=>$"{Count("色")}のぷよを同時に消す",
            42 or 43=>$"{subject}を{Count("個")}同時に消す",
            44 or 45=>$"{subject}を{Count("箇所")}で同時に消す",
            52 or 53=>$"{Count("個")}つながった{subject}を消す",
            _=>"未対応条件"};
    }
}