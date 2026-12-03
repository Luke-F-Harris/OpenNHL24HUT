<#
  Pester 5 tests for the screenshot action of .claude\skills\game-test\game.ps1.

  No game and no real emulator: a copy of the script runs in a temporary folder (with a
  space in its name) beside a small stand-in program called nhl24.exe. The stand-in has a
  window of the class the script looks for, notes the key messages it gets and writes a
  picture for F12 (game only) or left Alt + F12 (with overlays), named as the emulator
  names them.

  Run with: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1 -Path tests\scripts\game-test.Tests.ps1
#>

BeforeAll {
    $repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    $script:work = Join-Path ([IO.Path]::GetTempPath()) ('hut game test ' + [Guid]::NewGuid().ToString('N'))
    $skill = Join-Path $work '.claude\skills\game-test'
    $emu = Join-Path $work '.local\emu'
    $script:shots = Join-Path $emu 'user\screenshots'
    $script:results = Join-Path $work '.local\agent-test\run'
    $state = Join-Path $work '.local\state'
    New-Item -ItemType Directory -Force $skill, $shots, $results, $state | Out-Null
    $script:game = Join-Path $skill 'game.ps1'
    Copy-Item -LiteralPath (Join-Path $repo '.claude\skills\game-test\game.ps1') -Destination $game
    $script:keys = Join-Path $emu 'keys.txt'

    $exe = Join-Path $emu 'nhl24.exe'
    Add-Type -OutputAssembly $exe -OutputType WindowsApplication -TypeDefinition @'
using System;
using System.IO;
using System.Runtime.InteropServices;
public static class FakeGame {
    delegate IntPtr Proc(IntPtr window, uint message, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WindowClass {
        public uint style; public Proc proc; public int classExtra; public int windowExtra;
        public IntPtr instance; public IntPtr icon; public IntPtr cursor; public IntPtr background;
        public string menu; public string name;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Message { public IntPtr window; public uint message; public IntPtr w; public IntPtr l; public uint time; public int x; public int y; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref WindowClass c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint extended, string name, string title, uint style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr state);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DefWindowProcW(IntPtr window, uint message, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetMessageW(out Message m, IntPtr window, uint low, uint high);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DispatchMessageW(ref Message m);

    static string folder;
    static bool alt;
    static int count;
    static Proc proc = Handle;

    static void Picture(string kind) {
        var shots = Path.Combine(folder, "user\\screenshots");
        File.WriteAllText(Path.Combine(shots, "CUSA00000_" + DateTime.Now.Ticks + "_" + kind + "_" + (count++) + ".png"), kind);
    }

    static IntPtr Handle(IntPtr window, uint message, IntPtr w, IntPtr l) {
        if (message == 0x100 || message == 0x101 || message == 0x104 || message == 0x105) {
            bool down = message == 0x100 || message == 0x104;
            int key = (int)w;
            long bits = l.ToInt64();
            File.AppendAllText(Path.Combine(folder, "keys.txt"),
                (down ? "down " : "up ") + key + " scan " + ((bits >> 16) & 0xFF) + " extended " + ((bits >> 24) & 1) + "\r\n");
            if (key == 0x12) alt = down;
            if (key == 0x7B && down) {
                if (alt) {
                    Picture("hud");
                    // A newer game-only picture must not be taken for the one asked for.
                    System.Threading.Thread.Sleep(50);
                    Picture("game");
                } else {
                    Picture("game");
                }
            }
            return IntPtr.Zero;
        }
        return DefWindowProcW(window, message, w, l);
    }

    public static void Main() {
        folder = AppDomain.CurrentDomain.BaseDirectory;
        var c = new WindowClass { proc = proc, name = "SDL_app" };
        RegisterClassW(ref c);
        // Visible but far off the screen, and never activated.
        if (CreateWindowExW(0x08000080, "SDL_app", "stand-in", 0x90000000, -32000, -32000, 10, 10,
                IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) == IntPtr.Zero) return;
        File.WriteAllText(Path.Combine(folder, "ready.txt"), "ready");
        Message m;
        while (GetMessageW(out m, IntPtr.Zero, 0, 0) > 0) DispatchMessageW(ref m);
    }
}
'@
    $script:process = Start-Process -FilePath $exe -PassThru
    $ready = Join-Path $emu 'ready.txt'
    $deadline = (Get-Date).AddSeconds(20)
    while (-not (Test-Path -LiteralPath $ready) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 100 }
    if (-not (Test-Path -LiteralPath $ready)) { throw 'the stand-in game did not start' }

    @{ runner = 0; folder = $results; pid = $process.Id; startTicks = $process.StartTime.ToUniversalTime().Ticks } |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $state 'agent-test.json') -Encoding utf8

    function Invoke-Game([string[]]$more) {
        Remove-Item -LiteralPath $script:keys -ErrorAction SilentlyContinue
        $out = & powershell -NoProfile -ExecutionPolicy Bypass -File $script:game @more
        $code = $LASTEXITCODE
        $text = $out -join "`n"
        # The key releases may arrive just after the script has ended.
        Start-Sleep -Milliseconds 500
        $sent = @(if (Test-Path -LiteralPath $script:keys) { Get-Content -LiteralPath $script:keys })
        $picture = if ($text -match 'game: screenshot (.+\.png)') { $Matches[1] }
        return @{ Code = $code; Text = $text; Keys = $sent; Picture = $picture }
    }
}

AfterAll {
    if ($script:process -and -not $script:process.HasExited) {
        $script:process.Kill()
        [void]$script:process.WaitForExit(10000)
    }
    Remove-Item -LiteralPath $script:work -Recurse -Force -ErrorAction SilentlyContinue
}

Describe 'game.ps1 -Action Screenshot' {
    It 'sends F12 alone and keeps the picture of the game' {
        $result = Invoke-Game @('-Action', 'Screenshot', '-Name', 'plain')
        $result.Code | Should -Be 0 -Because $result.Text
        $result.Keys | Should -Be @('down 123 scan 88 extended 0', 'up 123 scan 88 extended 0')
        $result.Picture | Should -BeLike (Join-Path $script:results '*-plain.png')
        Get-Content -Raw -LiteralPath $result.Picture | Should -Be 'game'
    }

    It 'with -Overlays sends left Alt + F12, releases both and keeps the picture with overlays' {
        $result = Invoke-Game @('-Action', 'Screenshot', '-Name', 'keyboard', '-Overlays')
        $result.Code | Should -Be 0 -Because $result.Text
        $result.Keys | Should -Be @(
            'down 18 scan 56 extended 0',
            'down 123 scan 88 extended 0',
            'up 123 scan 88 extended 0',
            'up 18 scan 56 extended 0')
        $result.Picture | Should -BeLike (Join-Path $script:results '*-keyboard.png')
        Get-Content -Raw -LiteralPath $result.Picture | Should -Be 'hud'
    }
}
