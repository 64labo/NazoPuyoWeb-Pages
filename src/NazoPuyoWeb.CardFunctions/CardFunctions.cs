using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using NazoPuyoWeb.CardCore;
using System.Net;
using System.Text;

namespace NazoPuyoWeb.CardFunctions;

public sealed class CardFunctions(CardService service)
{
    [Function("PuzzleCard")]
    public Task<HttpResponseData> Card([HttpTrigger(AuthorizationLevel.Anonymous,"get","head",Route="p/{token}")] HttpRequestData request,string token)
        =>Respond(request,token,false);

    [Function("PuzzleImage")]
    public Task<HttpResponseData> Image([HttpTrigger(AuthorizationLevel.Anonymous,"get","head",Route="i/{token}.png")] HttpRequestData request,string token)
        =>Respond(request,token,true);

    [Function("Robots")]
    public async Task<HttpResponseData> Robots([HttpTrigger(AuthorizationLevel.Anonymous,"get","head",Route="robots.txt")] HttpRequestData request)
    {
        var response=request.CreateResponse(HttpStatusCode.OK);
        response.Headers.Add("Content-Type","text/plain; charset=utf-8");
        response.Headers.Add("Cache-Control","public, max-age=86400");
        if(request.Method!="HEAD")await response.Body.WriteAsync(Encoding.UTF8.GetBytes("User-agent: *\nAllow: /p/\nAllow: /i/\n"));
        return response;
    }

    async Task<HttpResponseData> Respond(HttpRequestData request,string token,bool image)
    {
        string? match=request.Headers.TryGetValues("If-None-Match",out var values)?string.Join(",",values):null;
        var result=service.Handle(token,image,match,request.Method=="HEAD");
        var response=request.CreateResponse((HttpStatusCode)result.Status);
        response.Headers.Add("Content-Type",result.ContentType);
        foreach(var entry in result.Headers)response.Headers.Add(entry.Key,entry.Value);
        if(result.Body.Length>0)await response.Body.WriteAsync(result.Body);
        return response;
    }
}
