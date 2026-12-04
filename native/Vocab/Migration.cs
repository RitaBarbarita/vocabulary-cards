using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Vocab
{
    // One-time transfer from the old browser version, which kept its cards in Edge's localStorage
    // and its images in IndexedDB. A headless Edge with the old profile opens the old HTML file
    // (so the storage origin matches) and the data is read over the DevTools protocol.
    public static class Migration
    {
        private const string CardsKey = "englishPhraseDatabase";
        private const string SettingsKey = "englishPhraseDatabaseSettings";
        private const string ImageDatabase = "englishPhraseDatabaseAttachments";

        public static async Task<int> Import(string browserProfile, string originalHtml, Store store, CancellationToken cancel, bool isolatedTest = false)
        {
            if (File.Exists(store.FileName))
                return store.Data.cards.Count;

            Action<string> log = step =>
                File.AppendAllText(Path.Combine(store.Root, "migration.log"), DateTime.UtcNow.ToString("s") + " " + step + "\n");
            log("Starting transfer");

            string edge = FindEdge();
            if (edge == null)
                throw new InvalidOperationException("Microsoft Edge is needed once to transfer the previous database.");
            if (!File.Exists(originalHtml))
                throw new FileNotFoundException("The previous application file was not found.");

            int port = FreeLoopbackPort();
            log("Starting exporter on loopback port " + port);
            var process = Process.Start(new ProcessStartInfo(edge,
                "--headless=new --remote-debugging-port=" + port + " --remote-debugging-address=127.0.0.1"
                + " --user-data-dir=\"" + browserProfile + "\" --no-first-run --disable-background-networking"
                + " --disable-background-mode --disable-extensions --allow-file-access-from-files "
                + (isolatedTest ? "--no-sandbox " : "") + "about:blank")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardError = true
            });
            var stderr = process.StandardError.ReadToEndAsync();
            try
            {
                string versionJson = await WaitForDebugger(port, process, cancel);
                if (versionJson == null)
                {
                    if (process.HasExited)
                        log("Exporter exit " + process.ExitCode + ": " + await stderr);
                    // Usually the old app is still open and holds the profile.
                    throw new IOException("Close the previous app, then retry the data transfer.");
                }

                log("Connecting to previous storage");
                var version = Json.Read<Dictionary<string, object>>(versionJson);
                using (var cdp = new DevTools())
                {
                    await cdp.Connect(Convert.ToString(version["webSocketDebuggerUrl"]), cancel);
                    string session = await OpenOriginalPage(cdp, originalHtml, log, cancel);

                    log("Reading cards");
                    var raw = (Dictionary<string, object>)await cdp.Evaluate(
                        "({cards:JSON.parse(localStorage.getItem('" + CardsKey + "')||'[]'),"
                        + "settings:JSON.parse(localStorage.getItem('" + SettingsKey + "')||'{}')})", session, cancel);
                    File.WriteAllText(Path.Combine(store.Root, "legacy-export.json"), Json.Write(raw));
                    var cards = Json.Read<List<Card>>(Json.Write(raw["cards"]));
                    var settings = Json.Read<UserSettings>(Json.Write(raw["settings"]));
                    if (cards == null)
                        throw new InvalidDataException("The previous database has an invalid format.");

                    log("Reading image storage");
                    await CopyImages(cdp, session, cards, store, cancel);

                    store.Data = new Database { cards = cards, settings = settings ?? new UserSettings() };
                    store.Data.settings.customSections = store.Data.settings.customSections ?? new List<string>();
                    store.Data.settings.customTopics = store.Data.settings.customTopics ?? new List<string>();
                    store.Save();

                    try
                    {
                        await cdp.Call("Browser.close", new { }, null, cancel);
                    }
                    catch (Exception)
                    {
                        // The process is killed below anyway.
                    }
                    return cards.Count;
                }
            }
            finally
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                        process.WaitForExit(5000);
                    }
                }
                catch (Exception)
                {
                    // Already gone.
                }
                process.Dispose();
            }
        }

        private static string FindEdge()
        {
            string[] candidates =
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft", "Edge", "Application", "msedge.exe")
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        private static int FreeLoopbackPort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }

        // Polls for up to ~10 seconds; returns null if Edge exited or never answered.
        private static async Task<string> WaitForDebugger(int port, Process process, CancellationToken cancel)
        {
            using (var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(2) })
            {
                for (int attempt = 0; attempt < 50; attempt++)
                {
                    cancel.ThrowIfCancellationRequested();
                    try
                    {
                        return await http.GetStringAsync("http://127.0.0.1:" + port + "/json/version");
                    }
                    catch (Exception)
                    {
                        // Not listening yet.
                    }
                    if (process.HasExited)
                        break;
                    await Task.Delay(200, cancel);
                }
            }
            return null;
        }

        // Opens the old HTML file with scripts disabled (so the old app does not run) and the network blocked.
        private static async Task<string> OpenOriginalPage(DevTools cdp, string originalHtml, Action<string> log, CancellationToken cancel)
        {
            var target = await cdp.Call("Target.createTarget", new { url = "about:blank" }, null, cancel);
            string targetId = Convert.ToString(target["targetId"]);
            var attached = await cdp.Call("Target.attachToTarget", new { targetId, flatten = true }, null, cancel);
            string session = Convert.ToString(attached["sessionId"]);

            await cdp.Call("Page.enable", new { }, session, cancel);
            await cdp.Call("Network.enable", new { }, session, cancel);
            await cdp.Call("Network.setBlockedURLs", new { urls = new[] { "http://*", "https://*" } }, session, cancel);
            await cdp.Call("Emulation.setScriptExecutionDisabled", new { value = true }, session, cancel);

            log("Opening original storage origin");
            string url = new Uri(originalHtml).AbsoluteUri;
            await cdp.Call("Page.navigate", new { url }, session, cancel);

            bool loaded = false;
            for (int attempt = 0; attempt < 100 && !loaded; attempt++)
            {
                var ready = await cdp.Evaluate("document.readyState==='complete' && location.href===" + Json.Write(url), session, cancel);
                loaded = ready is bool && (bool)ready;
                if (!loaded)
                    await Task.Delay(100, cancel);
            }
            if (!loaded)
                throw new IOException("The previous storage could not be opened.");

            // Our own Runtime.evaluate calls need JavaScript; the page's scripts have already been skipped.
            await cdp.Call("Emulation.setScriptExecutionDisabled", new { value = false }, session, cancel);
            return session;
        }

        private static async Task CopyImages(DevTools cdp, string session, List<Card> cards, Store store, CancellationToken cancel)
        {
            await cdp.Evaluate(
                "(async()=>{window.__vocabImageDb=await new Promise((resolve,reject)=>{"
                + "const r=indexedDB.open('" + ImageDatabase + "');r.onsuccess=()=>resolve(r.result);r.onerror=()=>reject(r.error);});"
                + "return true;})()", session, cancel);

            foreach (var card in cards)
            {
                card.Normalize();
                foreach (var attachment in card.attachments)
                {
                    cancel.ThrowIfCancellationRequested();
                    // Reads the blob and returns it as base64 (the part after "data:...;base64,").
                    var image = await cdp.Evaluate(
                        "(async()=>{return await new Promise((resolve,reject)=>{"
                        + "if(!window.__vocabImageDb.objectStoreNames.contains('images')){resolve(null);return;}"
                        + "const r=window.__vocabImageDb.transaction('images').objectStore('images').get(" + Json.Write(attachment.id) + ");"
                        + "r.onerror=()=>reject(r.error);"
                        + "r.onsuccess=()=>{if(!r.result||!r.result.blob){resolve(null);return;}"
                        + "const f=new FileReader();f.onload=()=>resolve(f.result.split(',')[1]);f.onerror=()=>reject(f.error);"
                        + "f.readAsDataURL(r.result.blob);};})})()", session, cancel);
                    if (image == null)
                        throw new InvalidDataException("Image \"" + attachment.name + "\" could not be transferred. The previous database was kept.");
                    File.WriteAllBytes(store.ImagePath(attachment.id), Convert.FromBase64String(Convert.ToString(image)));
                }
            }
        }

        // Minimal Chrome DevTools Protocol client: one request at a time, events are skipped.
        private sealed class DevTools : IDisposable
        {
            private const int MaxMessage = 256 * 1024 * 1024;

            private readonly ClientWebSocket socket = new ClientWebSocket();
            private int lastId;

            public Task Connect(string url, CancellationToken cancel)
            {
                return socket.ConnectAsync(new Uri(url), cancel);
            }

            public async Task<Dictionary<string, object>> Call(string method, object parameters, string session, CancellationToken cancel)
            {
                int id = ++lastId;
                var request = new Dictionary<string, object> { { "id", id }, { "method", method }, { "params", parameters } };
                if (session != null)
                    request["sessionId"] = session;
                var bytes = Encoding.UTF8.GetBytes(Json.Write(request));
                await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cancel);

                while (true)
                {
                    var message = Json.Read<Dictionary<string, object>>(await Receive(cancel));
                    if (!message.ContainsKey("id") || Convert.ToInt32(message["id"]) != id)
                        continue;
                    if (message.ContainsKey("error"))
                        throw new IOException(Json.Write(message["error"]));
                    return (Dictionary<string, object>)message["result"];
                }
            }

            private async Task<string> Receive(CancellationToken cancel)
            {
                using (var output = new MemoryStream())
                {
                    var buffer = new byte[64 * 1024];
                    WebSocketReceiveResult part;
                    do
                    {
                        part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancel);
                        if (part.MessageType == WebSocketMessageType.Close)
                            throw new IOException("Data transfer connection closed.");
                        output.Write(buffer, 0, part.Count);
                        if (output.Length > MaxMessage)
                            throw new InvalidDataException("Data transfer response too large.");
                    }
                    while (!part.EndOfMessage);
                    return Encoding.UTF8.GetString(output.ToArray());
                }
            }

            public async Task<object> Evaluate(string expression, string session, CancellationToken cancel)
            {
                var result = await Call("Runtime.evaluate", new { expression, returnByValue = true, awaitPromise = true }, session, cancel);
                if (result.ContainsKey("exceptionDetails"))
                    throw new IOException(Json.Write(result["exceptionDetails"]));
                var remote = (Dictionary<string, object>)result["result"];
                return remote.ContainsKey("value") ? remote["value"] : null;
            }

            public void Dispose()
            {
                socket.Dispose();
            }
        }
    }
}
