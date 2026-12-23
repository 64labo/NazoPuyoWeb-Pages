using NazoPuyoWeb.CardCore;
var builder=WebApplication.CreateBuilder(args);
var app=builder.Build();
var service=new CardService(
    Environment.GetEnvironmentVariable("CARD_PUBLIC_BASE_URL")??"http://localhost:7071/",
    Environment.GetEnvironmentVariable("CARD_PLAY_BASE_URL")??"https://64labo.github.io/NazoPuyoWeb-Pages/",allowLocal:true);
async Task Send(HttpContext c,string token,bool image)
{
    var r=service.Handle(token,image,c.Request.Headers.IfNoneMatch.ToString(),c.Request.Method=="HEAD");
    c.Response.StatusCode=r.Status;c.Response.ContentType=r.ContentType;
    foreach(var h in r.Headers)c.Response.Headers[h.Key]=h.Value;
    if(r.Body.Length>0)await c.Response.Body.WriteAsync(r.Body);
}
app.MapMethods("/p/{token}",["GET","HEAD"],(HttpContext c,string token)=>Send(c,token,false));
app.MapMethods("/i/{token}.png",["GET","HEAD"],(HttpContext c,string token)=>Send(c,token,true));
app.MapGet("/robots.txt",() => Results.Text("User-agent: *\nAllow: /p/\nAllow: /i/\n"));
app.Run();
