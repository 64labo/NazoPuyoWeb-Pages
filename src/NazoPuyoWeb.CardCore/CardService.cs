using System.Net;
using System.Security.Cryptography;
using System.Text;
using NazoPuyoWeb.Pages.Models;

namespace NazoPuyoWeb.CardCore;

public record CardResponse(int Status,string ContentType,byte[] Body,IReadOnlyDictionary<string,string> Headers);

public sealed class CardService
{
    // Public, canonical base URLs come from trusted app settings. Never use
    // Host/X-Forwarded-Host from a request to create metadata or redirects.
    readonly Uri cardBase, playBase;
    const int MaxToken=3+(2095*4+2)/3;
    const string RendererVersion="1";
    const string Script="location.replace(document.getElementById('play').href);";
    static readonly string ScriptHash=Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Script)));

    public CardService(string publicCardBase,string publicPlayBase,bool allowLocal=false)
    {
        cardBase=Base(publicCardBase,allowLocal);
        playBase=Base(publicPlayBase,allowLocal);
    }
    static Uri Base(string value,bool allowLocal)
    {
        if(!Uri.TryCreate(value,UriKind.Absolute,out var uri)||
            !(uri.Scheme=="https"||allowLocal&&uri.Scheme=="http"&&uri.IsLoopback)||
            !string.IsNullOrEmpty(uri.UserInfo)||!string.IsNullOrEmpty(uri.Query)||!string.IsNullOrEmpty(uri.Fragment)||
            !uri.AbsolutePath.EndsWith('/')||!value.EndsWith('/'))throw new ArgumentException("Configure an absolute HTTPS base URL, ending in /");
        return uri;
    }
    static PuzzleSpec Decode(string token)
    {
        if(token.Length is <4 or >MaxToken||!token.StartsWith("v2.",StringComparison.Ordinal)||
            token.AsSpan(3).ContainsAnyExcept("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_"))
            throw new FormatException("Invalid link");
        return PuzzleSpec.FromFragment("#p="+token);
    }
    static string Escape(string value)=>WebUtility.HtmlEncode(value);
    static string Tag(string token,bool image)
        =>'"'+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(RendererVersion+(image?":png:":":html:")+token)))+'"';
    static bool Match(string? value,string tag)
        =>value is not null && value.Split(',').Any(x=>x.Trim() is "*"||x.Trim()==tag||x.Trim()=="W/"+tag);
    static CardResponse Error(int status,bool head=false)
        =>new(status,"text/plain; charset=utf-8",head?[]:Encoding.UTF8.GetBytes("問題リンクが無効です。"),
            new Dictionary<string,string>{{"Cache-Control","no-store"},{"X-Content-Type-Options","nosniff"}});
    public CardResponse Handle(string token,bool image,string? ifNoneMatch=null,bool head=false)
    {
        PuzzleSpec spec;
        try { spec=Decode(token); }
        catch (Exception ex) when(ex is FormatException or OverflowException or ArgumentException)
        {return Error(404,head);}
        // Include base configuration for the HTML ETag: a change to either
        // destination cannot return a stale 304 for an old HTML card.
        string tag=Tag(image?token:token+"|"+cardBase.AbsoluteUri+"|"+playBase.AbsoluteUri,image);
        var headers=new Dictionary<string,string>{
            ["Cache-Control"]=image?"public, max-age=604800":"public, max-age=86400",
            ["ETag"]=tag,["X-Content-Type-Options"]="nosniff",
            ["Referrer-Policy"]="no-referrer"};
        string contentType=image?"image/png":"text/html; charset=utf-8";
        if(!image)headers["Content-Security-Policy"]=$"default-src 'none'; script-src 'sha256-{ScriptHash}'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";
        if(Match(ifNoneMatch,tag))return new(304,contentType,[],headers);
        if(head)return new(200,contentType,[],headers);
        if(image)return new(200,contentType,CardRenderer.Render(spec),headers);
        var canonical=new Uri(cardBase,"p/"+token).AbsoluteUri;
        var imageUrl=new Uri(cardBase,"i/"+token+".png").AbsoluteUri;
        var play=new UriBuilder(playBase){Fragment="p="+token}.Uri.AbsoluteUri;
        string title="謎ぷよ Studio | "+GoalPresentation.Text(spec);
        string desc=$"{RulePresentation.Tokens(spec).Length}手の謎ぷよ。{RulePresentation.Drops[RulePresentation.Drop(spec)]} / {RulePresentation.Boards[RulePresentation.Board(spec)]}。";
        string html=$"""
            <!doctype html><html lang="ja"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{Escape(title)}</title>
            <link rel="canonical" href="{Escape(canonical)}">
            <meta property="og:type" content="website">
            <meta property="og:site_name" content="謎ぷよ Studio">
            <meta property="og:title" content="{Escape(title)}">
            <meta property="og:description" content="{Escape(desc)}">
            <meta property="og:url" content="{Escape(canonical)}">
            <meta property="og:image" content="{Escape(imageUrl)}">
            <meta property="og:image:secure_url" content="{Escape(imageUrl)}">
            <meta property="og:image:type" content="image/png">
            <meta property="og:image:width" content="{CardRenderer.Width}">
            <meta property="og:image:height" content="{CardRenderer.Height}">
            <meta property="og:image:alt" content="{Escape(title)}">
            <meta name="twitter:card" content="summary_large_image">
            <meta name="twitter:title" content="{Escape(title)}">
            <meta name="twitter:description" content="{Escape(desc)}">
            <meta name="twitter:image" content="{Escape(imageUrl)}">
            <meta name="twitter:image:alt" content="{Escape(title)}">
            </head><body><h1>{Escape(title)}</h1><p>{Escape(desc)}</p>
            <p><a id="play" href="{Escape(play)}">問題をプレイする</a></p>
            <script>{Script}</script></body></html>
            """;
        return new(200,contentType,Encoding.UTF8.GetBytes(html),headers);
    }
}
