param([string]$Out, [string]$Name = 'CapellixQuiet*', [int]$Seconds = 120, [int]$EveryMs = 80)
# Records the windows of the given process (setup or app) with PrintWindow, cut to the visible frame.
# Works while the window is in the background and never captures anything else on the screen.
# Files are named <ms>_<pid>.png. Run in Windows PowerShell 5 (System.Drawing).
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Drawing; using System.Runtime.InteropServices;
public static class Rec {
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);
  public struct RECT { public int L, T, R, B; }
  public static void Init() { SetProcessDPIAware(); }
  public static bool Shot(IntPtr h, string path) {
    if (!IsWindowVisible(h)) return false;
    RECT w, f; GetWindowRect(h, out w);
    if (DwmGetWindowAttribute(h, 9, out f, 16) != 0) f = w;
    int ww = w.R - w.L, wh = w.B - w.T, fw = f.R - f.L, fh = f.B - f.T;
    if (fw < 200 || fh < 200) return false;
    using (var b = new Bitmap(ww, wh)) {
      using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); }
      using (var c = b.Clone(new Rectangle(f.L - w.L, f.T - w.T, fw, fh), b.PixelFormat)) c.Save(path);
    }
    return true;
  }
}
'@
[Rec]::Init()
New-Item -ItemType Directory -Force $Out | Out-Null
$sw = [Diagnostics.Stopwatch]::StartNew(); $n = 0
while ($sw.Elapsed.TotalSeconds -lt $Seconds) {
  foreach ($p in Get-Process -Name $Name -ErrorAction SilentlyContinue) {
    if ($p.MainWindowHandle -ne 0) {
      $f = Join-Path $Out ("{0:D6}_{1}.png" -f [int]$sw.Elapsed.TotalMilliseconds, $p.Id)
      if ([Rec]::Shot($p.MainWindowHandle, $f)) { $n++ }
    }
  }
  Start-Sleep -Milliseconds $EveryMs
}
"$n frames"
