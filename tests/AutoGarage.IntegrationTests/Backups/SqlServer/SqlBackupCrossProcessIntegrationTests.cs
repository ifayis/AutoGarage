
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

[Collection("SqlServerBackup")]
[Trait("Category", "CrossProcessLock")]
public sealed class SqlBackupCrossProcessIntegrationTests
{
    private static string NewMutexName() =>
        @"Global\AutoGarage.C75B.Tests." +
        Guid.NewGuid().ToString("N");

    [Fact]
    public async Task SQL130_SecondProcess_WaitsUntilRelease()
    {
        var mutexName = NewMutexName();

        var first = await SqlBackupCrossProcessLock.AcquireAsync(
            mutexName);

        Process? child = null;

        try
        {
            const string script = """
                $ErrorActionPreference = 'Stop'
                $mutex = [System.Threading.Mutex]::new(
                    $false, 'MUTEX_NAME')

                try {
                    if ($mutex.WaitOne(500)) {
                        $mutex.ReleaseMutex()
                        [Console]::WriteLine('UNEXPECTED_ACQUIRED')
                        exit 2
                    }

                    [Console]::WriteLine('BLOCKED')

                    if (-not $mutex.WaitOne(10000)) {
                        [Console]::WriteLine('TIMEOUT')
                        exit 3
                    }

                    try {
                        [Console]::WriteLine('ACQUIRED')
                    }
                    finally {
                        $mutex.ReleaseMutex()
                    }
                }
                finally {
                    $mutex.Dispose()
                }
                """;

            child = StartChild(script, mutexName);

            var firstSignal = await ReadSignalAsync(child);

            Assert.Equal("BLOCKED", firstSignal);

            first.Dispose();

            var secondSignal = await ReadSignalAsync(child);

            Assert.Equal("ACQUIRED", secondSignal);

            await child.WaitForExitAsync()
                .WaitAsync(TimeSpan.FromSeconds(15));

            Assert.Equal(0, child.ExitCode);
        }
        finally
        {
            first.Dispose();

            if (child is not null)
                await StopChildAsync(child);
        }
    }

    [Fact]
    public async Task SQL131_CancelledWait_DoesNotReleaseOtherProcess()
    {
        var mutexName = NewMutexName();

        const string script = """
            $ErrorActionPreference = 'Stop'
            $mutex = [System.Threading.Mutex]::new(
                $false, 'MUTEX_NAME')

            $acquired = $false

            try {
                $acquired = $mutex.WaitOne(10000)

                if (-not $acquired) {
                    [Console]::WriteLine('TIMEOUT')
                    exit 3
                }

                [Console]::WriteLine('ACQUIRED')

                $instruction = [Console]::ReadLine()

                if ($instruction -ne 'RELEASE') {
                    [Console]::WriteLine('INVALID_INSTRUCTION')
                    exit 4
                }

                $mutex.ReleaseMutex()
                $acquired = $false

                [Console]::WriteLine('RELEASED')
            }
            finally {
                if ($acquired) {
                    $mutex.ReleaseMutex()
                }

                $mutex.Dispose()
            }
            """;

        using var child = StartChild(script, mutexName);

        try
        {
            Assert.Equal(
                "ACQUIRED",
                await ReadSignalAsync(child));

            using var cancellation =
                new CancellationTokenSource(
                    TimeSpan.FromMilliseconds(250));

            await Assert.ThrowsAnyAsync<
                OperationCanceledException>(
                async () =>
                {
                    using var lease =
                        await SqlBackupCrossProcessLock.AcquireAsync(
                            mutexName,
                            cancellation.Token);
                });

            Assert.False(child.HasExited);

            await child.StandardInput.WriteLineAsync("RELEASE");
            await child.StandardInput.FlushAsync();

            Assert.Equal(
                "RELEASED",
                await ReadSignalAsync(child));

            await child.WaitForExitAsync()
                .WaitAsync(TimeSpan.FromSeconds(15));

            Assert.Equal(0, child.ExitCode);

            using var recovered =
                await SqlBackupCrossProcessLock.AcquireAsync(
                    mutexName);

            Assert.NotNull(recovered);
        }
        finally
        {
            await StopChildAsync(child);
        }
    }

    [Fact]
    public async Task SQL132_KilledOwner_DetectsAbandonedMutex()
    {
        var mutexName = NewMutexName();

        using var anchor = new Mutex(false, mutexName);

        const string script = """
            $ErrorActionPreference = 'Stop'
            $mutex = [System.Threading.Mutex]::new(
                $false, 'MUTEX_NAME')

            if (-not $mutex.WaitOne(10000)) {
                [Console]::WriteLine('TIMEOUT')
                exit 3
            }

            [Console]::WriteLine('ACQUIRED')

            // Parent will terminate this process while
            // it owns the mutex.
            [Console]::ReadLine() | Out-Null

            $mutex.ReleaseMutex()
            $mutex.Dispose()
            """;

        using var child = StartChild(script, mutexName);

        try
        {
            Assert.Equal(
                "ACQUIRED",
                await ReadSignalAsync(child));

            child.Kill(entireProcessTree: true);

            await child.WaitForExitAsync()
                .WaitAsync(TimeSpan.FromSeconds(15));

            var exception =
                await Assert.ThrowsAsync<
                    InvalidOperationException>(
                    async () =>
                    {
                        using var lease =
                            await SqlBackupCrossProcessLock.AcquireAsync(
                                mutexName);
                    });

            Assert.Contains(
                "abandoned",
                exception.Message,
                StringComparison.OrdinalIgnoreCase);

        }
        finally
        {
            await StopChildAsync(child);
        }
    }

    private static Process StartChild(
        string script,
        string mutexName)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "These cross-process tests require Windows.");
        }

        var powershellPath = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.System),
            "WindowsPowerShell",
            "v1.0",
            "powershell.exe");

        if (!File.Exists(powershellPath))
        {
            throw new FileNotFoundException(
                "Windows PowerShell executable not found.",
                powershellPath);
        }

        var actualScript = script.Replace(
            "MUTEX_NAME",
            mutexName,
            StringComparison.Ordinal);

        var encoded = Convert.ToBase64String(
            Encoding.Unicode.GetBytes(actualScript));

        var startInfo = new ProcessStartInfo
        {
            FileName = powershellPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-EncodedCommand");
        startInfo.ArgumentList.Add(encoded);

        return Process.Start(startInfo)
            ?? throw new InvalidOperationException(
                "Failed to start independent mutex process.");
    }

    private static async Task<string> ReadSignalAsync(
        Process child)
    {
        var line = await child.StandardOutput
            .ReadLineAsync()
            .WaitAsync(TimeSpan.FromSeconds(15));

        if (line is null)
        {
            var error = await child.StandardError
                .ReadToEndAsync()
                .WaitAsync(TimeSpan.FromSeconds(5));

            throw new InvalidOperationException(
                "Child process exited without a signal. " +
                error);
        }

        return line.Trim();
    }

    private static async Task StopChildAsync(
        Process child)
    {
        try
        {
            if (!child.HasExited)
                child.Kill(entireProcessTree: true);

            await child.WaitForExitAsync()
                .WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch (InvalidOperationException)
        {
        }
    }
}
