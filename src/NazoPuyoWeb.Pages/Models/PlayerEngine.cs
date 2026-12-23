using Microsoft.JSInterop;

namespace NazoPuyoWeb.Pages.Models;
public class EngineResult
{
    public int[][]? Frames {get;set;}
    public int[]? RotationSource {get;set;}
    public int[]? RotatedBoard {get;set;}
    public int[] Board {get;set;}=[];
    public int[]?[]? Moves {get;set;}
    public int Chains {get;set;}
    public bool Dead {get;set;}
    public bool Won {get;set;}
    public int Mask {get;set;}
    public uint Count {get;set;}
}
public sealed class PlayerEngine(IJSRuntime js)
{
    public ValueTask<EngineResult> Run(int command,PuzzleSpec spec,int[] board,int[] op,int[]? move=null,int mask=0,uint count=0)
        => js.InvokeAsync<EngineResult>("nazoPlayer.run",command,spec.Route,RulePresentation.EngineBoardRule(spec),spec.GroupSize,spec.Code,
            spec.Selector,spec.Target,spec.AtLeast,mask,count,board,op,move);
}
