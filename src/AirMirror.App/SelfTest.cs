using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;

namespace AirMirror.App;

/// <summary>
/// Checks the real window end to end, without a phone and without changing anything on the PC: the page loads from
/// the app folder, draws from the controller's state, and a button press travels page -> app -> controller -> page.
/// </summary>
internal static class SelfTest
{
    public static async Task<int> RunAsync(Application app, MainWindow window, AppHost host, string resultFile)
    {
        var lines = new List<string>();
        bool ok = true;
        void Check(string what, bool pass, string? detail = null)
        {
            lines.Add($"{(pass ? "PASS" : "FAIL")}  {what}{(detail is null ? "" : "  [" + detail + "]")}");
            if (!pass) ok = false;
        }

        try
        {
            Task first = await Task.WhenAny(window.Ready, Task.Delay(TimeSpan.FromSeconds(25)));
            Check("the page loaded and said it is ready", first == window.Ready && window.Ready.IsCompletedSuccessfully);

            if (window.Ready.IsCompletedSuccessfully)
            {
                string? screen = await WaitForAsync(window, "document.querySelector('.screen.active')?.dataset.screen ?? ''", s => s.Length > 0);
                Check("the first screen is drawn from the app's state", screen == "landing", screen);

                string info = await Eval(window, "JSON.stringify({title:document.title,screens:document.querySelectorAll('.screen').length," +
                    "font:getComputedStyle(document.body).fontFamily,hero:(document.getElementById('hero')?.children.length??0)>0," +
                    "primary:document.getElementById('land-primary')?.textContent})");
                using JsonDocument d = JsonDocument.Parse(info);
                JsonElement r = d.RootElement;
                Check("window title and page title are Air Mirror", r.GetProperty("title").GetString() == "Air Mirror" && window.Title == "Air Mirror");
                Check("all screens are present", r.GetProperty("screens").GetInt32() >= 18, r.GetProperty("screens").GetInt32().ToString());
                Check("text is set in Times New Roman", r.GetProperty("font").GetString()!.Contains("Times New Roman", StringComparison.OrdinalIgnoreCase));
                Check("the illustration is present", r.GetProperty("hero").GetBoolean());
                Check("a first-time install offers Get Started, not Start", r.GetProperty("primary").GetString() == "Get Started");

                // Round trip: press Get Started in the page, expect the controller's answer to come back as a new screen.
                await Eval(window, "document.getElementById('land-primary').click(); 0");
                string? afterGo = await WaitForAsync(window, "document.querySelector('.screen.active')?.dataset.screen ?? ''", s => s != "landing");
                Check("pressing Get Started reaches the controller and comes back as the network step", afterGo == "net", afterGo);
                Check("the controller itself agrees", host.Controller.State.Screen == "net", host.Controller.State.Screen);

                await Eval(window, "document.querySelector('[data-screen=net] [data-cmd=back]').click(); 0");
                string? back = await WaitForAsync(window, "document.querySelector('.screen.active')?.dataset.screen ?? ''", s => s == "landing");
                Check("Back returns to the first screen", back == "landing", back);

                // The picture window, with a small synthetic gradient (not a phone picture): it must show the pixels it is given,
                // close quietly when the app closes it, and report it when the person closes it.
                ViewerSink v = host.Viewer;
                int byUser = 0;
                v.ClosedByUser += () => Interlocked.Increment(ref byUser);
                const int W = 64, H = 128;
                var px = new byte[W * H * 4];
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = (y * W + x) * 4; px[i] = (byte)(x * 4); px[i + 1] = (byte)y; px[i + 2] = 200; px[i + 3] = 255; }
                v.Open(); v.Present(px, W, H);
                await Task.Delay(500);
                Check("the picture window opens", v.IsOpen);
                Check("it shows exactly the pixels it was given", v.PixelAt(10, 20) == (200 << 16 | 20 << 8 | 40), v.PixelAt(10, 20).ToString("X6"));
                v.Close();
                await Task.Delay(300);
                Check("closing it from the app is quiet and leaves no window", !v.IsOpen && byUser == 0);
                v.Open(); v.Present(px, W, H);
                await Task.Delay(300);
                v.CloseLikeUser();
                await Task.Delay(300);
                Check("closing it by hand is reported (this is what means Disconnect)", !v.IsOpen && byUser == 1, $"reported {byUser}");
                await host.Controller.WaitIdleAsync();
                Check("with nothing connected that changes nothing", host.Controller.State.Screen == "landing", host.Controller.State.Screen);

                string csp = await Eval(window, "document.querySelector('meta[http-equiv=Content-Security-Policy]')?.content ?? ''");
                Check("the page has a content security policy", csp.Contains("default-src 'none'"));
            }
        }
        catch (Exception ex)
        {
            Check("self-test ran without an unexpected error", false, ex.GetType().Name + ": " + ex.Message);
        }

        lines.Add(ok ? "ALL CHECKS PASSED" : "SOME CHECKS FAILED");
        await File.WriteAllTextAsync(resultFile, string.Join(Environment.NewLine, lines) + Environment.NewLine, new UTF8Encoding(false));
        int code = ok ? 0 : 1;
        app.Shutdown(code);
        return code;
    }

    private static async Task<string> Eval(MainWindow w, string js)
    {
        string json = await w.Web.CoreWebView2.ExecuteScriptAsync(js);
        // ExecuteScriptAsync returns JSON: a string result comes back quoted.
        return JsonSerializer.Deserialize<JsonElement>(json) is { ValueKind: JsonValueKind.String } e ? e.GetString() ?? "" : json;
    }

    private static async Task<string> WaitForAsync(MainWindow w, string js, Func<string, bool> until, int seconds = 10)
    {
        string last = "";
        DateTime end = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < end)
        {
            last = await Eval(w, js);
            if (until(last)) return last;
            await Task.Delay(150);
        }
        return last;
    }
}
