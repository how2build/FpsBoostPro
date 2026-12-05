using System.Diagnostics;
using System.Text;
namespace FpsBoostPro.Core;

public static class Shell
{
    public static (int code, string output) Run(string file, string args, int timeoutMs = 90000)
    {
        try
        {
            var psi = new ProcessStartInfo(file, args)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using var p = Process.Start(psi);
            var o = p.StandardOutput.ReadToEndAsync();
            var e = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs)) { try { p.Kill(true); } catch { } return (-1, "timeout"); }
            Task.WaitAll(o, e);
            return (p.ExitCode, (o.Result + e.Result).Trim());
        }
        catch (Exception ex) { return (-1, ex.Message); }
    }

    public static (int code, string output) PowerShell(string script) =>
        Run("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand "
            + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));
}
