using System.Diagnostics;

namespace Minerva.Git;

public class GitCommandRunner
{
    public async Task<(string Output, string Error, int ExitCode)> RunAsync(
        string workingDirectory,
        string arguments,
        CancellationToken ct = default)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            }
        };

        process.Start();
        var outputTask = process.StandardOutput.ReadToEndAsync(ct);
        var errorTask = process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);

        return (await outputTask, await errorTask, process.ExitCode);
    }

    public async Task<(string Output, string Error, int ExitCode)> RunGhAsync(
        string workingDirectory,
        string arguments,
        CancellationToken ct = default)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "gh",
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            }
        };

        try
        {
            process.Start();
            var outTask = process.StandardOutput.ReadToEndAsync(ct);
            var errTask = process.StandardError.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);
            return (await outTask, await errTask, process.ExitCode);
        }
        catch
        {
            return (string.Empty, "gh CLI not available", -1);
        }
    }
}
