namespace NazoPuyoWeb.Pages.Models;

// Shared by the editor and image-link-card server; wire rules are unchanged.
public static class GoalPresentation
{
    public static readonly string[] Selectors=["全体","赤","緑","青","黄","紫","おじゃま","全色"];
    public static readonly IReadOnlyDictionary<int,string> ConditionNames=new Dictionary<int,string>{
        [2]="全消し",[10]="累計色数ちょうど",[11]="累計色数以上",[12]="累計個数ちょうど",[13]="累計個数以上",
        [30]="連鎖ちょうど",[31]="連鎖以上",[32]="連鎖ちょうど＋全消し",[33]="連鎖以上＋全消し",
        [40]="同時色数ちょうど",[41]="同時色数以上",[42]="同時個数ちょうど",[43]="同時個数以上",
        [44]="同時連結塊数ちょうど",[45]="同時連結塊数以上",[52]="個別塊サイズちょうど",[53]="個別塊サイズ以上"};
    public static int DisplayCode(PuzzleSpec spec)=>spec.Route==3&&spec.AtLeast?spec.Code+1:spec.Code;
    public static string Text(PuzzleSpec spec)=>spec.Route==3
        ?spec.Code==2?PonClearText(spec):spec.Code==32?$"{spec.Target}連鎖{(spec.AtLeast?"以上":"ちょうど")} ＋ {PonClearText(spec)}":$"{spec.Target}連鎖{(spec.AtLeast?"以上":"ちょうど")}"
        :ConditionNames.TryGetValue(DisplayCode(spec),out var name)?(spec.Code==2?$"{Selectors[spec.Selector]} {name}":$"{name} {spec.Target}（{Selectors[spec.Selector]}）"):"未対応条件";
    public static string PonClearText(PuzzleSpec spec)=>spec.Selector==0?"全消し":$"{Selectors[spec.Selector]}ぷよ全消し";
}
