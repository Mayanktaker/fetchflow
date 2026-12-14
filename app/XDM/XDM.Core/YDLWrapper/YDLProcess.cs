// © Mayanktaker Computers & Web Development | https://mayanktaker.com
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using TraceLog;
using XDM.Core;
using XDM.Core.Util;

namespace YDLWrapper
{
    public class YDLProcess
    {
        // A lookup that hangs (dead network, stuck site) must not own a thread forever
        private const int DefaultTimeoutMs = 120_000;

        public Uri? Uri { get; set; }
        public string? UserName { get; set; }
        public string? Password { get; set; }
        public string? JsonOutputFile { get; set; }
        public string? BrowserName { get; set; } //Fetch cookies from browser

        // Wall-clock ceiling for one yt-dlp run
        public int TimeoutMs { get; set; } = DefaultTimeoutMs;

        private Process? ydlProc;

        // Deletes the temp JSON the lookup wrote. The file lives in the system temp
        // directory (tmpfs on many Linux distributions), so a leftover is RAM that
        // stays allocated until the next reboot.
        public void DeleteOutputFile()
        {
            var path = JsonOutputFile;
            JsonOutputFile = null;
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Failed to delete yt-dlp json output");
            }
        }

        // Kills a running lookup, called when the user leaves the page
        public void Cancel()
        {
            if (ydlProc != null)
            {
                try
                {
                    ydlProc.Kill();
                }
                catch
                {
                }
            }
        }

        // Kills the whole process tree where the runtime supports it. This file is
        // also compiled into the .NET Framework 4.7.2 Windows build, which only has
        // the single-process Kill().
        private static void KillTree(Process process)
        {
            try
            {
#if NET5_0_OR_GREATER
                process.Kill(true);
#else
                process.Kill();
#endif
            }
            catch
            {
            }
        }

        public void Start()
        {
            var exec = FindYDLBinary();
            var pb = new ProcessStartInfo
            {
                FileName = exec.Path,
            };

            var fetchCookieArgs = string.Empty;
            if (exec.BinaryType == YtBinaryType.YtDlp && !string.IsNullOrEmpty(BrowserName))
            {
                fetchCookieArgs = $"--cookies-from-browser {BrowserName}";
            }

            var sb = new StringBuilder();
            foreach (var arg in new string[] {
                "--no-warnings", "-q", "-i", "-J",
                fetchCookieArgs,
                Uri!.ToString() })
            {
                sb.Append(" " + arg);
            }

            if (!string.IsNullOrEmpty(UserName))
            {
                sb.Append(" --username ").Append(UserName);
                if (!string.IsNullOrEmpty(Password))
                {
                    sb.Append(" --password ").Append(Password);
                }
            }

            pb.Arguments = sb.ToString();

            Log.Debug($"{exec.Path} {pb.Arguments}");

            pb.RedirectStandardOutput = true;
            pb.CreateNoWindow = true;
            pb.UseShellExecute = false;
            pb.RedirectStandardError = true;
            pb.RedirectStandardInput = false;
            pb.StandardOutputEncoding = Encoding.UTF8;
            JsonOutputFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
            Log.Debug("Opening youtube-dl json file: " + JsonOutputFile);

            var succeeded = false;
            try
            {
                // Declared inside the try so the stream is closed before the finally
                // block, which may delete the file (Windows refuses to delete an open one)
                using var fs = new FileStream(JsonOutputFile!,
                    FileMode.Create, FileAccess.ReadWrite);

                ydlProc = Process.Start(pb);
                if (ydlProc == null)
                {
                    throw new InvalidOperationException("yt-dlp process could not be started");
                }
                ydlProc.OutputDataReceived += (a, b) =>
                {
                    if (b.Data == null)
                    {
                        return;
                    }
                    try
                    {
                        var bytes = Encoding.UTF8.GetBytes(b.Data);
                        fs.Write(bytes, 0, bytes.Length);
                    }
                    catch (ObjectDisposedException)
                    {
                        // A callback that lands after the kill/close is not an error
                    }
                    catch (IOException)
                    {
                        // Same for a stream torn down underneath a late line
                    }
                };
                ydlProc.ErrorDataReceived += (a, b) =>
                {
                    if (b.Data != null)
                    {
                        Log.Debug(b.Data);
                    }
                };

                ydlProc.BeginOutputReadLine();
                // stderr must be drained too: with a redirected stream that nobody
                // reads, enough stderr output fills the pipe buffer and the child
                // blocks forever inside WaitForExit
                ydlProc.BeginErrorReadLine();

                if (!ydlProc.WaitForExit(TimeoutMs))
                {
                    KillTree(ydlProc);
                    throw new TimeoutException(
                        "yt-dlp did not finish within " + (TimeoutMs / 1000) + "s");
                }
                // Second, unbounded wait so the async output handlers finish writing
                ydlProc.WaitForExit();
                fs.Flush();

                var exitCode = ydlProc.ExitCode;

                if (exitCode != 0)
                {
                    Log.Debug("Non-zero error code from youtube-dl: " + exitCode);
                    throw new Exception("Non-zero error code from youtube-dl: " + exitCode);
                }
                succeeded = true;
            }
            finally
            {
                // Stop late output callbacks before the stream and handle go away
                try { ydlProc?.CancelOutputRead(); } catch { }
                try { ydlProc?.CancelErrorRead(); } catch { }
                ydlProc?.Dispose();
                ydlProc = null;
                if (!succeeded)
                {
                    // A failed lookup leaves no caller to parse the output, so drop it now
                    DeleteOutputFile();
                }
            }
        }

        private static YtBinaryType GetYtBinaryType(string executableName)
        {
            if (executableName.StartsWith("yt-dlp"))
            {
                return YtBinaryType.YtDlp;
            }
            return YtBinaryType.Yt;
        }

        public static YtBinary FindYDLBinary()
        {
            //var executableName = Environment.OSVersion.Platform == PlatformID.Win32NT ? "youtube-dl.exe" : "youtube-dl";
            var executableNames = Environment.OSVersion.Platform == PlatformID.Win32NT
                ? new string[] { "yt-dlp_x86.exe", "youtube-dl.exe" }
                : new string[] { "yt-dlp", "yt-dlp_linux", "youtube-dl" };
            string? binPath = null;
            string? execName = null;
            var found = false;
            foreach (var executableName in executableNames)
            {
                execName = executableName;
                var path = Path.Combine(Config.AppDir, executableName);
                if (File.Exists(path))
                {
                    found = true;
                    binPath = path;
                    break;
                }
                path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, executableName);
                if (File.Exists(path))
                {
                    found = true;
                    binPath = path;
                    break;
                }
                var ydlPathEnvVar = Environment.GetEnvironmentVariable("YOUTUBEDL_HOME");
                if (ydlPathEnvVar != null)
                {
                    path = Path.Combine(ydlPathEnvVar, executableName);
                    if (File.Exists(path))
                    {
                        found = true;
                        binPath = path;
                        break;
                    }
                }
                path = PlatformHelper.FindExecutableFromSystemPath(executableName);
                if (path != null)
                {
                    found = true;
                    binPath = path;
                    break;
                }
            }
            if (found)
            {
                return new YtBinary { BinaryType = GetYtBinaryType(execName!), Path = binPath! };
            }
            throw new FileNotFoundException("YoutubeDL executable not found");
        }


        //private void ProcessJson()
        //{
        //    using (StreamReader reader = File.OpenText(@"C:\Users\subhro\Desktop\80a44682-5ea8-4193-bc52-34ee568ce9bb.json"/*JsonOutputFile*/))
        //    {
        //        JObject o = (JObject)JToken.ReadFrom(new JsonTextReader(reader));
        //        o[]
        //    }
        //}
    }
}
