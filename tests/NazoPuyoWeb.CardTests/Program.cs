using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Net;
using NazoPuyoWeb.CardCore;
using NazoPuyoWeb.Pages.Models;

var service=new CardService("https://preview.example.test/","https://play.example.test/studio/");
int passed=0;
string outDir=args[1];Directory.CreateDirectory(outDir);
var options=new JsonSerializerOptions{PropertyNameCaseInsensitive=true};
var cases=new List<(string, PuzzleSpec)>();
using(var doc=JsonDocument.Parse(File.ReadAllBytes(args[0]))){
    int i=0;
    foreach(var import in doc.RootElement.GetProperty("imports").EnumerateArray()){
        cases.Add(($"import-{++i:D3}",JsonSerializer.Deserialize<PuzzleSpec>(import.GetProperty("spec"),options)!));
    }
}
foreach(int route in new[]{4,5,6})foreach(int rule in new[]{0,3}){
    var p=PuzzleSpec.New(route) with {PonRule=rule,Operations=PuzzleSpec.New(route).Operations+" O:64,0,12,1,0,2 R C W:1"};
    p.Board[0]=7;p.Board[1]=8;p.Board[2]=9;p.Board[3]=6;p.Board[4]=3;p.Board[5]=3;
    p.Board[10]=3;p.Board[11]=3;p.Board[72]=5;
    cases.Add(($"unified-{route}-{rule}",p));
}
foreach(int code in PuzzleSpec.IpsCodes)foreach(int selector in Enumerable.Range(0,8)){
    var p=PuzzleSpec.New(4) with {Code=code,Selector=selector,Target=63,GroupSize=72};
    cases.Add(($"goal-{code}-{selector}",p));
}
cases.Add(("max-size",PuzzleSpec.New(4) with {Operations=string.Join(" ",Enumerable.Repeat("O:64,64,64,64,64,64",256))}));
cases.Add(("long",PuzzleSpec.New(4) with {Operations=string.Join(" ",Enumerable.Repeat("rr",26))}));
cases.Add(("user",PuzzleSpec.FromFragment("#p=v2.AAUEAwGhIQQgEgQgBAJABEABQAEAAaP1")));
var exact=PuzzleSpec.New(4) with {Target=14,Code=30,Selector=3};
Assert(GoalPresentation.Text(exact)=="ちょうど14連鎖する"&&!GoalPresentation.UsesSelector(exact),"exact chains");
Assert(GoalPresentation.Text(exact with {Code=31})=="14連鎖以上する","minimum chains");
Assert(PuzzleSpec.FromFragment(exact.ShareFragment()).Selector==3,"legacy selector preserved");
Assert(GoalPresentation.Text(exact with {Code=52,Target=5,Selector=1})=="ちょうど5個つながった赤ぷよを消す","exact connected group");
Assert(GoalPresentation.Text(exact with {Code=53,Target=5,Selector=1})=="5個以上つながった赤ぷよを消す","minimum connected group");
Assert(GoalPresentation.Text(exact with {Code=32,Selector=1})=="ちょうど14連鎖して赤ぷよをすべて消す","combined goal");
foreach(int code in PuzzleSpec.IpsCodes)Assert(GoalPresentation.UsesSelector(code)==(code is not (10 or 11 or 30 or 31 or 40 or 41)),"selector visibility");
foreach(int code in new[]{2,30,32})foreach(bool atLeast in new[]{false,true}){
    if(code==2&&atLeast)continue;
    var p=PuzzleSpec.New(3) with {Code=code,AtLeast=atLeast,Selector=code==30?0:1,Target=code==2?0:14};
    cases.Add(($"pon-{code}-{atLeast}",p));
}
cases.Add(("chain-14",exact));
var watch=Stopwatch.StartNew();
foreach(var (name,p) in cases)
{
    string token=p.ShareFragment()[3..];
    CardResponse card=service.Handle(token,false), image=service.Handle(token,true);
    Assert(card.Status==200&&card.ContentType=="text/html; charset=utf-8","card 200");
    string html=Encoding.UTF8.GetString(card.Body);
    Assert(html.Contains("summary_large_image")&&html.Contains(WebUtility.HtmlEncode(GoalPresentation.Text(p))),"goal/X markup");
    Assert(!html.Contains("Studio")&&!html.Contains("og:site_name"),"no branding in metadata");
    Assert(html.Contains(".png?v=3"),"new cache key");
    Assert(html.Contains("https://preview.example.test/i/"+token+".png")&&html.Contains("https://preview.example.test/p/"+token),"canonical");
    Assert(html.Contains("https://play.example.test/studio/#p="+token)&&html.Contains("id=\"play\""),"play fallback");
    Assert(!html.Contains("http-equiv=\"refresh\"")&&card.Headers.ContainsKey("Content-Security-Policy"),"HTML not crawler redirect");
    Assert(image.Status==200&&image.ContentType=="image/png"&&image.Body.Length<5_000_000,"image size");
    Assert(image.Body.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}),"PNG signature");
    Assert(BinaryPrimitives.ReadInt32BigEndian(image.Body.AsSpan(16))==1200&&BinaryPrimitives.ReadInt32BigEndian(image.Body.AsSpan(20))==600,"dimensions");
    Assert(service.Handle(token,true,image.Headers["ETag"]).Status==304&&service.Handle(token,true,image.Headers["ETag"]).Body.Length==0,"conditional GET");
    Assert(service.Handle(token,true,head:true).Body.Length==0,"HEAD");
    Assert(service.Handle(token,false,card.Headers["ETag"]).Status==304,"conditional card");
    var altered=new CardService("https://other.example.test/","https://play.example.test/studio/");
    Assert(altered.Handle(token,false,card.Headers["ETag"]).Status==200,"config-sensitive ETag");
    AssertSafeZone(image.Body);
    File.WriteAllBytes(Path.Combine(outDir,name+".png"),image.Body);
    passed++;
}
const string importBase="https://nazopuyo-card-64labo.azurewebsites.net/p/";
foreach(var (name,spec) in cases){
    var fragment=spec.ShareFragment();
    var link=importBase+fragment[3..];
    Assert(PuzzleImport.Import(link).ShareFragment()==fragment,"card import "+name);
    Assert(PuzzleImport.Import(link+"?utm_source=x").ShareFragment()==fragment,"tracked card import "+name);
    Assert(PuzzleImport.Import(fragment).ShareFragment()==fragment,"ordinary share import "+name);
}
var valid=cases.Last().Item2.ShareFragment()[3..];
foreach(string invalid in new[]{importBase+"v1.bad",importBase+valid+"A",importBase+valid+"/",
    importBase+valid+"#p="+valid,importBase+valid+".png",importBase+valid.Replace("v2.","v2.%41"),
    "https://nazopuyo-card-64labo.azurewebsites.net/i/"+valid+".png",
    "https://nazopuyo-card-64labo.azurewebsites.net.evil.test/p/"+valid,
    "http://nazopuyo-card-64labo.azurewebsites.net/p/"+valid,
    "https://nazopuyo-card-64labo.azurewebsites.net:444/p/"+valid,
    "https://user@nazopuyo-card-64labo.azurewebsites.net/p/"+valid}){
    try{_=PuzzleImport.Import(invalid);throw new Exception("Invalid card URL accepted: "+invalid);}
    catch(FormatException){}
}
Console.WriteLine($"{cases.Count*3+11} card import cases");
foreach(string bad in new[]{"", "v1.bad", "v2."+new string('A',2800), valid+"=",valid+"A", "v2.<script>", "v2.a/b", "v2.%22", "v2.日本語",valid[..^1]+(valid[^1]=='A'?"B":"A")})
{
    Assert(service.Handle(bad,false).Status==404&&service.Handle(bad,true).Status==404,"invalid payload");
    passed++;
}
foreach(string invalid in new[]{"http://evil.test/","https://user@evil.test/","https://example.test/?x=1","https://example.test/#x","https://example.test"})
{
    try{_=new CardService(invalid,"https://play.example.test/");throw new Exception("Bad config accepted");}
    catch(ArgumentException){}
    passed++;
}
Console.WriteLine($"{passed} card / guard cases, {cases.Count} PNGs, {watch.Elapsed.TotalSeconds:F2}s total");
static void Assert(bool b,string m){if(!b)throw new Exception(m);}

static void AssertSafeZone(byte[] png)
{
    using var data=new MemoryStream();
    for(int i=8;i<png.Length;){
        int n=BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(i));
        if(png.AsSpan(i+4,4).SequenceEqual("IDAT"u8))data.Write(png,i+8,n);
        i+=n+12;
    }
    data.Position=0;
    using var zip=new System.IO.Compression.ZLibStream(data,System.IO.Compression.CompressionMode.Decompress);
    var row=new byte[1200*3+1];
    for(int y=0;y<600;y++){
        zip.ReadExactly(row);
        Assert(row[0]==0,"filter");
        if(y<500||y>=558)continue;
        for(int x=48;x<1152;x++)Assert(row[1+3*x]==255&&row[2+3*x]==255&&row[3+3*x]==255,"safe zone must be blank");
    }
}