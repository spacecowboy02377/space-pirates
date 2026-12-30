using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.StaticFiles;
using Solar;

#if DIRECT
if(args.Contains("--harbour"))return Harbour.Run(args);
#endif
var root=AppContext.BaseDirectory;
string Arg(string key,string fallback){int n=Array.IndexOf(args,key);return n<0||n+1>=args.Length?fallback:args[n+1];}
var site=Path.GetFullPath(Arg("--site",Path.Combine(root,"Flight")));
var saves=Path.GetFullPath(Arg("--saves",Path.Combine(root,"Saves")));
var pinned=args.Contains("--no-browser");
var port=int.Parse(Arg("--port","0"));
if(!File.Exists(Path.Combine(site,"index.html"))){Console.Error.WriteLine("Cannot find Flight/index.html. Run the playtest packaging script.");return 1;}
var builder=WebApplication.CreateSlimBuilder(new WebApplicationOptions{Args=Array.Empty<string>(),ContentRootPath=site});
builder.Logging.ClearProviders();builder.Logging.AddSimpleConsole(x=>x.SingleLine=true);builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.WebHost.ConfigureKestrel(k=>{k.Listen(IPAddress.Loopback,port);k.AddServerHeader=false;});
var app=builder.Build();app.UseWebSockets(new WebSocketOptions{KeepAliveInterval=TimeSpan.FromSeconds(15)});
const int MaxClients=8;
using var slots=new SemaphoreSlim(MaxClients,MaxClients);
long recent=Environment.TickCount64;
app.Use(async (context,next)=>{
    var req=context.Request;var res=context.Response;
    if(req.Host.Host!="127.0.0.1"||req.Host.Port!=context.Connection.LocalPort||!IPAddress.IsLoopback(context.Connection.RemoteIpAddress)){
        res.StatusCode=403;return;
    }
    res.Headers["X-Content-Type-Options"]="nosniff";res.Headers["Referrer-Policy"]="no-referrer";
    res.Headers["Content-Security-Policy"]="default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'self' blob: ws://127.0.0.1:"+context.Connection.LocalPort+"; object-src 'none'; frame-ancestors 'none'; base-uri 'none'";
    if(req.Path=="/flight"){
        if(!context.WebSockets.IsWebSocketRequest||req.Headers.Origin!="http://127.0.0.1:"+context.Connection.LocalPort){res.StatusCode=403;return;}
        // Reserve before upgrade. A reconnect can arrive just before Kestrel reports the old reset.
        if(!await slots.WaitAsync(150,context.RequestAborted)){res.StatusCode=403;return;}
        try{
            using var socket=await context.WebSockets.AcceptWebSocketAsync();
            await new Bridge(socket,saves).Serve(context.RequestAborted);
            // Reply only after the frame writer has stopped and any solo lease is released.
            if(socket.State==WebSocketState.CloseReceived)
                await socket.CloseOutputAsync(socket.CloseStatus??WebSocketCloseStatus.NormalClosure,
                    socket.CloseStatusDescription,context.RequestAborted);
        }catch(OperationCanceledException){}catch(WebSocketException){}
        finally{Interlocked.Exchange(ref recent,Environment.TickCount64);slots.Release();}return;
    }
    if(req.Path=="/")req.Path="/index.html";
    await next();
});
var types=new FileExtensionContentTypeProvider();types.Mappings[".glb"]="model/gltf-binary";types.Mappings[".hdr"]="application/octet-stream";types.Mappings[".webp"]="image/webp";types.Mappings[".woff2"]="font/woff2";
app.UseStaticFiles(new StaticFileOptions{FileProvider=new PhysicalFileProvider(site),ContentTypeProvider=types});
await app.StartAsync();string url=app.Urls.First();Console.WriteLine("SOLAR CUTTHROATS   /   "+url);
if(!pinned){
    Console.WriteLine("Keep this window open while playing. Close the flight tab to finish.");
    try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch(System.ComponentModel.Win32Exception){Console.WriteLine("Open the address above in Edge or Chrome.");}
    _=Task.Run(async ()=>{while(!app.Lifetime.ApplicationStopping.IsCancellationRequested){await Task.Delay(2500);if(slots.CurrentCount==MaxClients&&Environment.TickCount64-Interlocked.Read(ref recent)>45000){app.Lifetime.StopApplication();return;}}});
}
await app.WaitForShutdownAsync();return 0;
