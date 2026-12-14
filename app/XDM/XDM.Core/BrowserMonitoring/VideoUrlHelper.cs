// © Mayanktaker Computers & Web Development | https://mayanktaker.com
// © 2026 Mayanktaker | Based on XDM by subhra74 (https://github.com/subhra74/xdm)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using XDM.Core.Util;
using System.IO;
using XDM.Core.MediaParser.Hls;
using XDM.Core.MediaParser.Dash;
using XDM.Core.MediaParser.YouTube;
using System.Security.Cryptography;
using TraceLog;
using XDM.Core.Clients.Http;
using XDM.Core.Downloader.Progressive.DualHttp;
using XDM.Core.Downloader.Progressive.SingleHttp;
using XDM.Core.Downloader.Adaptive.Dash;
using XDM.Core.Downloader.Adaptive.Hls;
using XDM.Core.Downloader;
using System.Threading;
using YDLWrapper;

#if !NET5_0_OR_GREATER
using XDM.Compatibility;
#endif

namespace XDM.Core.BrowserMonitoring
{
    static class VideoUrlHelper
    {
        private static string lastProcessedYtUrl = string.Empty;
        private static object lockObject = new object();
        private static DashInfo lastVid;
        private static List<DashInfo> videoQueue = new();
        private static List<DashInfo> audioQueue = new();
        // referersToSkip has been moved to NetworkHelper
        private static Dictionary<string, DateTime> m3u8MpdTabs = new(); // Time-expiring tab tracker for manifest suppression
        private static Dictionary<string, (DateTime Timestamp, List<YDLVideoEntry> Result)> ydlCache = new();
        private static System.Timers.Timer ydlCacheEvictionTimer;
        // Bounds: a long browsing session must not grow these without limit
        private const int MaxYdlCacheEntries = 32;
        private const int MaxSuspectedMp4Fragments = 4096;
        // At most two yt-dlp lookups run at once; the rest wait instead of each
        // holding a thread and a child process while the first ones time out
        private static readonly SemaphoreSlim ydlGate = new(2, 2);

        // Checks whether a tab is actively streaming an HLS/DASH manifest within the last 15 seconds
        private static bool IsTabLockedForManifest(string tabId)
        {
            if (string.IsNullOrEmpty(tabId)) return false;
            lock (m3u8MpdTabs)
            {
                if (m3u8MpdTabs.TryGetValue(tabId, out var timestamp))
                {
                    if ((DateTime.UtcNow - timestamp).TotalSeconds < 15)
                    {
                        return true;
                    }
                    m3u8MpdTabs.Remove(tabId);
                }
                return false;
            }
        }

        // Marks a tab as currently receiving an HLS/DASH manifest
        private static void MarkTabManifest(string tabId)
        {
            if (string.IsNullOrEmpty(tabId)) return;
            lock (m3u8MpdTabs)
            {
                m3u8MpdTabs[tabId] = DateTime.UtcNow;
            }
        }

        // Resets tab lockouts when a tab navigates or changes media
        public static void ClearTabState(string tabId)
        {
            if (!string.IsNullOrEmpty(tabId))
            {
                lock (m3u8MpdTabs)
                {
                    m3u8MpdTabs.Remove(tabId);
                }
            }
            lastProcessedYtUrl = string.Empty;
        }

        // Supported streaming domains for yt-dlp multi-site capture
        private static readonly HashSet<string> SupportedYdlDomains = new(StringComparer.OrdinalIgnoreCase)
        {
            "youtube.com", "youtu.be",
            "vimeo.com",
            "dailymotion.com",
            "facebook.com", "fb.watch",
            "instagram.com",
            "twitter.com", "x.com",
            "twitch.tv",
            "bilibili.com",
            "tiktok.com",
            "reddit.com"
        };
        private static HashSet<string> suspectedMp4Fragments = new();
        // Suspected-fragment lookups arrive on IPC connection threads, so the set needs
        // its own gate (HashSet is not safe for concurrent Add/Contains/Clear)
        private static readonly object suspectedFragmentsLock = new();

        static VideoUrlHelper()
        {
            // Evict ydlCache entries older than 5 minutes every 10 minutes
            ydlCacheEvictionTimer = new System.Timers.Timer(10 * 60 * 1000);
            ydlCacheEvictionTimer.Elapsed += (_, _) =>
            {
                lock (ydlCache)
                {
                    var expired = ydlCache.Where(kv => (DateTime.Now - kv.Value.Timestamp).TotalMinutes >= 5)
                                         .Select(kv => kv.Key).ToList();
                    foreach (var k in expired) ydlCache.Remove(k);
                }
            };
            ydlCacheEvictionTimer.AutoReset = true;
            ydlCacheEvictionTimer.Start();
        }

        public static void ProcessMediaMessage(Message message)
        {
            // Server-side safety net: drop autocomplete/telemetry/SW/sticker noise
            // even if an older extension build forwards it.
            if (NetworkHelper.IsNoiseUrl(message.Url))
            {
                return;
            }
            var contentType = message.GetResponseHeaderFirstValue("Content-Type");
            if (contentType == null)
            {
                return;
            }

            if (VideoUrlHelper.IsYtFormat(contentType, message.Url))
            {
                VideoUrlHelper.ProcessPostYtFormats(message);
            }

            if (VideoUrlHelper.IsHLS(contentType) || VideoUrlHelper.IsHLSUrl(message.Url))
            {
                VideoUrlHelper.ProcessHLSVideo(message);
            }

            if (VideoUrlHelper.IsDASH(contentType) || VideoUrlHelper.IsDASHUrl(message.Url))
            {
                VideoUrlHelper.ProcessDashVideo(message);
            }

            if (!VideoUrlHelper.ProcessYtDashSegment(message))
            {
                if (VideoUrlHelper.IsNormalVideo(contentType, message.Url, message.GetContentLength(), message.TabId))
                {
                    VideoUrlHelper.ProcessNormalVideo(message);
                }
            }
        }

        internal static bool IsNormalVideo(string contentType, string url, long size, string tabId)
        {
            if (size > 0 && size < Config.Instance.MinVideoSize * 1024)
            {
                return false;
            }
            if (IsTabLockedForManifest(tabId))
            {
                return false;
            }
            if (NetworkHelper.IsNoiseUrl(url))
            {
                return false;
            }
            var lowUrl = (url ?? string.Empty).ToLowerInvariant();
            var lowCt = (contentType ?? string.Empty).ToLowerInvariant();
            // Images, pages, scripts and API payloads are never "normal videos"
            if (lowCt.StartsWith("image/") || lowCt.Contains("text/") ||
                lowCt.Contains("json") || lowCt.Contains("javascript") ||
                lowCt.Contains("xml"))
            {
                return false;
            }
            if (lowUrl.Contains("init.mp4"))
            {
                var fragmentRoot = new Uri(new Uri(url), ".").AbsoluteUri;
                lock (suspectedFragmentsLock)
                {
                    // Bounded so a long fMP4 stream cannot pin one entry per fragment forever
                    if (suspectedMp4Fragments.Count >= MaxSuspectedMp4Fragments)
                    {
                        suspectedMp4Fragments.Clear();
                    }
                    suspectedMp4Fragments.Add(fragmentRoot);
                }
                return false;
            }
            lock (suspectedFragmentsLock)
            {
                if (suspectedMp4Fragments.Contains(new Uri(new Uri(url), ".").AbsoluteUri))
                {
                    return false;
                }
            }
            return (contentType != null && !(contentType.Contains("f4f") ||
                                contentType.Contains("m4s") || url.Contains("abst") ||
                                url.Contains("f4x") || url.Contains(".fbcdn") ||
                                lowUrl.Contains("fbsbx.com")
                                || url.Contains("http://127.0.0.1:9614")));
        }

        internal static void ProcessPostYtFormats(Message message)
        {
            //var file = message.File ?? FileHelper.GetFileName(new Uri(message.Url));
            var manifest = DownloadManifest(message);
            if (manifest == null)
            {
                Log.Debug("Failed to download youtube manifest: " + message.Url);
                return;
            }
            //var manifestText = File.ReadAllText(manifest);
            //Log.Debug("Text: {text}", manifestText);

            try
            {
                var kv = YoutubeDataFormatParser.GetFormatsFromText(manifest);
                var dualVideoItems = kv.Key;
                var videoItems = kv.Value;
                Log.Debug("DualVideoItems: " + dualVideoItems.Count + " VideoItems: " + videoItems.Count);
                message.RequestHeaders.Remove("Content-Type");

                if (dualVideoItems != null && dualVideoItems.Count > 0)
                {
                    lock (ApplicationContext.CoreService)
                    {
                        var list = new List<KeyValuePair<DualSourceHTTPDownloadInfo, StreamingVideoDisplayInfo>>();
                        foreach (var item in dualVideoItems)
                        {
                            var fileExt = item.MediaContainer;
                            var mediaItem = new DualSourceHTTPDownloadInfo
                            {
                                Uri1 = item.VideoUrl,
                                Uri2 = item.AudioUrl,
                                Headers1 = message.RequestHeaders,
                                Headers2 = message.RequestHeaders,
                                File = FileHelper.SanitizeFileName(item.Title) + "." + fileExt,
                                Cookies1 = message.Cookies,
                                Cookies2 = message.Cookies
                            };

                            var size = item.Size > 0 ? FormattingHelper.FormatSize(item.Size) : string.Empty;
                            var displayInfo = new StreamingVideoDisplayInfo
                            {
                                Quality = $"[{fileExt.ToUpperInvariant()}] {size} {item.FormatDescription}",
                                Size = item.Size,
                                CreationTime = DateTime.Now
                            };

                            //var displayText = $"[{fileExt.ToUpperInvariant()}] {size} {item.FormatDescription}";
                            list.Add(new KeyValuePair<DualSourceHTTPDownloadInfo, StreamingVideoDisplayInfo>(mediaItem, displayInfo));
                            //ApplicationContext.Core.AddVideoNotification(displayText, mediaItem);
                        }
                        ApplicationContext.VideoTracker.AddVideoNotifications(list);
                    }
                }
                if (videoItems != null && videoItems.Count > 0)
                {
                    lock (ApplicationContext.CoreService)
                    {
                        var list = new List<KeyValuePair<SingleSourceHTTPDownloadInfo, StreamingVideoDisplayInfo>>();
                        foreach (var item in videoItems)
                        {
                            var fileExt = item.MediaContainer;
                            var mediaItem = new SingleSourceHTTPDownloadInfo
                            {
                                Uri = item.MediaUrl,
                                Headers = message.RequestHeaders,
                                File = FileHelper.SanitizeFileName(item.Title) + "." + fileExt,
                                Cookies = message.Cookies
                            };
                            var size = item.Size > 0 ? FormattingHelper.FormatSize(item.Size) : string.Empty;
                            var displayText = $"[{fileExt.ToUpperInvariant()}] {size} {item.FormatDescription}";

                            var displayInfo = new StreamingVideoDisplayInfo
                            {
                                Quality = $"[{fileExt.ToUpperInvariant()}] {size} {item.FormatDescription}",
                                Size = item.Size,
                                CreationTime = DateTime.Now
                            };

                            list.Add(new KeyValuePair<SingleSourceHTTPDownloadInfo, StreamingVideoDisplayInfo>(mediaItem, displayInfo));
                        }
                        ApplicationContext.VideoTracker.AddVideoNotifications(list);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Failed to parse youtube manifest");
            }
        }

        internal static void ProcessDashVideo(Message message)
        {
            var file = message.File ?? FileHelper.GetFileName(new Uri(message.Url));
            Log.Debug("Downloading MPD manifest: " + message.Url);
            if (!string.IsNullOrEmpty(message.TabId))
            {
                MarkTabManifest(message.TabId);
            }
            NetworkHelper.AddToSkippedRefererList(message.GetRequestHeaderFirstValue("Referer"));

            var manifest = DownloadManifest(message);
            if (manifest == null) { return; }
            var manifestText = manifest;
            Log.Debug("MPD playlist");
            var mediaEntries = MpdParser.Parse(manifestText.Split('\n'), message.Url);
            if (mediaEntries.Count < 1) return;

            Log.Debug("Manifest contains: " + mediaEntries.Count);
            var count = 0;
            foreach (var plc in mediaEntries)
            {
                foreach (var kv in plc)
                {
                    Representation? video = kv.Key;
                    Representation? audio = kv.Value;
                    //prefix added for multi period
                    var prefix = (count == 0 ? "" : count.ToString() + " ");

                    if (video != null && audio != null)
                    {
                        if (video.Segments.Count == 1 && audio.Segments.Count == 1)
                        {
                            Log.Debug("DASH manifest contains 1 audio and 1 video, making it DualSourceHTTPDownload");
                            var fileExt = (((video.MimeType + "").Contains("mp4") && (audio.MimeType + "").Contains("mp4")) ? "mp4" : "mkv");
                            var mediaItem = new DualSourceHTTPDownloadInfo
                            {
                                Uri1 = video.Segments[0].ToString(),
                                Uri2 = audio.Segments[0].ToString(),
                                Headers1 = message.RequestHeaders,
                                Headers2 = message.RequestHeaders,
                                File = prefix + FileHelper.SanitizeFileName(file) + "." + fileExt,
                                Cookies1 = message.Cookies,
                                Cookies2 = message.Cookies
                            };
                            var displayText = $"[{fileExt.ToUpperInvariant()}] {GetQualityString(video, audio)}";
                            Log.Debug("Display text dash: " + displayText);
                            ApplicationContext.VideoTracker.AddVideoNotification(new StreamingVideoDisplayInfo
                            {
                                Quality = displayText,
                                CreationTime = DateTime.Now
                            }, mediaItem);
                        }
                        else
                        {
                            var fileExt = (((video.MimeType + "").Contains("mp4") && (audio.MimeType + "").Contains("mp4")) ? "mp4" : "mkv");
                            var mediaItem = new MultiSourceDASHDownloadInfo
                            {
                                VideoSegments = video.Segments,
                                AudioSegments = audio.Segments,
                                Headers = message.RequestHeaders,
                                File = prefix + FileHelper.SanitizeFileName(file) + "." + fileExt,
                                Cookies = message.Cookies,
                                Duration = Math.Max(video.Duration, audio.Duration),
                                Url = message.Url,
                                VideoMimeType = video.MimeType,
                                AudioMimeType = audio.MimeType
                            };
                            var displayText = $"[{fileExt.ToUpperInvariant()}] {GetQualityString(video, audio)}";
                            Log.Debug("Display text hls: " + displayText);
                            ApplicationContext.VideoTracker.AddVideoNotification(new StreamingVideoDisplayInfo
                            {
                                Quality = displayText,
                                CreationTime = DateTime.Now
                            }, mediaItem);
                        }
                    }
                    else if (video != null)
                    {
                        Log.Debug("DASH manifest contains no audio and 1 video, making it SingleSourceHTTPDownload");
                        AddSingleItem(video, message, prefix, false, file);
                    }
                    else if (audio != null)
                    {
                        Log.Debug("DASH manifest contains 1 audio and no video, making it SingleSourceHTTPDownload");
                        AddSingleItem(audio, message, prefix, true, file);
                    }
                    else
                    {
                        Log.Debug("No audio or video in dash mpd");
                    }
                }
                count++;
            }
        }

        private static void AddSingleItem(Representation item, Message message, string prefix, bool audio, string file)
        {
            var fileExt = (item.MimeType + "").Contains("mp4") ? "mp4" : "mkv";
            var mediaItem = new SingleSourceHTTPDownloadInfo
            {
                Uri = item.Segments[0].ToString(),
                Headers = message.RequestHeaders,
                File = prefix + FileHelper.SanitizeFileName(file) + "." + fileExt,
                Cookies = message.Cookies
            };
            var quality = audio ? GetQualityString(null, item) : GetQualityString(item, null);
            var displayText = $"[{fileExt.ToUpperInvariant()}] {quality}";
            Log.Debug("Display text hls: " + displayText);
            ApplicationContext.VideoTracker.AddVideoNotification(new StreamingVideoDisplayInfo
            {
                Quality = displayText,
                CreationTime = DateTime.Now
            }, mediaItem);
        }

        private static string GetQualityString(Representation video, Representation audio)
        {
            string GetVideoResolution(Representation video)
            {
                return video.Height > 0 ? video.Height + "p " : "";
            }
            string GetAudioLanguage(Representation audio)
            {
                return audio.Language != null && audio.Language != "und" ? audio.Language + " " : "";
            }
            string GetBandwidth(params Representation[] args)
            {
                var sum = 0L;
                foreach (var arg in args)
                {
                    if (arg != null && arg.Bandwidth > 0) sum += arg.Bandwidth;
                }
                return sum > 0 ? (sum / 1024) + " Kbps " : "";
            }
            var text = new StringBuilder();
            if (video != null && audio != null)
            {
                text.Append(GetVideoResolution(video) + GetBandwidth(video, audio) + " " + GetAudioLanguage(audio));
            }
            else if (video != null)
            {
                text.Append(GetVideoResolution(video) + GetBandwidth(video, audio));
            }
            else if (audio != null)
            {
                text.Append(GetAudioLanguage(audio) + GetBandwidth(video, audio));
            }
            return text.ToString();
        }

        internal static void ProcessHLSVideo(Message message)
        {
            Log.Debug("Downloading HLS manifest: " + message.Url);

            if (!string.IsNullOrEmpty(message.TabId))
            {
                MarkTabManifest(message.TabId);
            }
            NetworkHelper.AddToSkippedRefererList(message.GetRequestHeaderFirstValue("Referer"));

            var manifest = DownloadManifest(message);
            if (manifest != null)
            {
                var manifestText = manifest;
                if (manifestText.Contains(HlsParser.EXT_X_STREAM_INF))
                {
                    Log.Debug("Master playlist: " + message.Url);
                    var playlists = HlsParser.ParseMasterPlaylist(manifestText.Split('\n'), message.Url);
                    if (playlists != null && playlists.Count > 0)
                    {
                        Log.Debug("Master playlist contains: " + playlists.Count);
                        foreach (var plc in playlists)
                        {
                            var type = (plc.AudioPlaylist != null && plc.VideoPlaylist != null ? "MP4" : "TS");
                            var video = new MultiSourceHLSDownloadInfo
                            {
                                VideoUri = plc.VideoPlaylist?.ToString(),
                                AudioUri = plc.AudioPlaylist?.ToString(),
                                Headers = message.RequestHeaders,
                                File = FileHelper.SanitizeFileName(message.File ?? (FileHelper.GetFileName(new Uri(message.Url)))) +
                                (plc.AudioPlaylist != null && plc.VideoPlaylist != null ?
                                "." + type.ToLowerInvariant() : "." + type.ToLowerInvariant()),
                                Cookies = message.Cookies
                            };

                            var displayText = $"{type} {plc.Quality}";
                            Log.Debug("Display text hls: " + plc.Quality);
                            ApplicationContext.VideoTracker.AddVideoNotification(new StreamingVideoDisplayInfo
                            {
                                Quality = displayText,
                                CreationTime = DateTime.Now,
                                TabId = message.TabId
                            }, video);
                        }
                    }
                }
                else
                {
                    if (manifestText.Contains(HlsParser.EXT_X_I_FRAMES_ONLY))
                    {
                        Log.Debug("Skipping EXT_X_I_FRAMES_ONLY: " + message.Url);
                        return;
                    }
                    Log.Debug("Not Master playlist");
                    var mediaPlaylist = HlsParser.ParseMediaSegments(manifestText.Split('\n'), message.Url);
                    if (mediaPlaylist == null) return;
                    var file = FileHelper.GetFileName(mediaPlaylist.MediaSegments.Last().Url);
                    var container = FileExtensionHelper.GuessContainerFormatFromSegmentExtension(Path.GetExtension(file));
                    var video = new MultiSourceHLSDownloadInfo
                    {
                        VideoUri = message.Url,
                        Headers = message.RequestHeaders,
                        File = FileHelper.SanitizeFileName(message.File ?? FileHelper.GetFileName(new Uri(message.Url))) + ".ts",
                        Cookies = message.Cookies,
                    };
                    var displayText = $"[{container}]";
                    ApplicationContext.VideoTracker.AddVideoNotification(new StreamingVideoDisplayInfo
                    {
                        Quality = displayText,
                        CreationTime = DateTime.Now,
                        TabId = message.TabId
                    }, video);
                }
            }
        }

        public static bool ProcessYtDashSegment(Message message)
        {
            try
            {
                var url = new Uri(message.Url);
                if (!(url.Host.Contains(".youtube.") || url.Host.Contains(".googlevideo.")))
                {
                    return false;
                }
                var contentType = message.GetResponseHeaderValue("Content-Type")?[0]?.ToLowerInvariant();
                if (!(contentType != null && (contentType.Contains("audio/") ||
                    contentType.Contains("video/") ||
                    contentType.Contains("application/octet"))))
                {
                    return false;
                }
                var lowUrl = message.Url.ToLowerInvariant();
                if (!(lowUrl.Contains("videoplayback") && lowUrl.Contains("itag")))
                {
                    return false;
                }
                var kv = ParsingHelper.ParseKeyValuePair(message.Url, '?');
                var path = kv.Key;
                var query = kv.Value;

                string[] arr = query.Split('&');
                var yt_url = new StringBuilder();
                yt_url.Append(path + "?");
                int itag = 0;
                long clen = 0;
                String id = "";
                String mime = "";

                for (int i = 0; i < arr.Length; i++)
                {
                    var str = arr[i];
                    var kv1 = ParsingHelper.ParseKeyValuePair(str, '=');
                    var success = !string.IsNullOrEmpty(kv1.Key);
                    var key = kv1.Key;
                    var val = kv1.Value;
                    if (!success)
                    {
                        continue;
                    }

                    if (key.StartsWith("range"))
                    {
                        continue;
                    }

                    if (key == "itag")
                    {
                        itag = Int32.Parse(val);
                    }

                    if (key == "clen")
                    {
                        clen = Int64.Parse(val);
                    }

                    if (key.StartsWith("mime"))
                    {
                        mime = Uri.UnescapeDataString(val);
                    }

                    if (str.StartsWith("id"))
                    {
                        id = val;
                    }

                    yt_url.Append(str);
                    if (i < arr.Length - 1)
                    {
                        yt_url.Append('&');
                    }
                }
                if (itag != 0 && IsNormalVideo(itag))
                {
                    return false;
                }

                var info = new DashInfo()
                {
                    Url = yt_url.ToString(),
                    Length = clen,
                    IsVideo = mime.StartsWith("video"),
                    ITag = itag,
                    ID = id,
                    Mime = mime,
                    Headers = message.RequestHeaders,
                    Cookies = message.Cookies
                };

                if (AddToQueue(info))
                {
                    if (!info.IsVideo && mime.StartsWith("audio/"))
                    {
                        HandleDashAudio(info, message);
                    }
                    var di = GetDASHPair(info);
                    if (di == null)
                    {
                        return true;
                    }
                    var video = CreateDualSourceHTTPDownloadInfo(di, info, message);
                    //    new DualSourceHTTPDownloadInfo
                    //{
                    //    Uri1 = di.Url,
                    //    Uri2 = info.Url,
                    //    Headers1 = di.Headers,
                    //    Headers2 = info.Headers,
                    //    File = FileHelper.SanitizeFileName(message.File ?? FileHelper.GetFileName(new Uri(message.Url))) + ".mkv",
                    //    Cookies1 = di.Cookies,
                    //    Cookies2 = info.Cookies,
                    //    ContentLength = di.Length + info.Length
                    //};

                    var size = di.Length + info.Length;
                    Log.Debug("Itag: " + info.ITag + " " + di.ITag);
                    var quality = Itags.GetValueOrDefault(info.IsVideo ? info.ITag : di.ITag, "MKV");

                    var displayText = $"[{quality}] {(size > 0 ? FormattingHelper.FormatSize(size) : string.Empty)}";
                    ApplicationContext.VideoTracker.AddVideoNotification(new StreamingVideoDisplayInfo
                    {
                        Quality = displayText,
                        Size = size,
                        CreationTime = DateTime.Now,
                        TabUrl = message.TabUrl,
                        TabId = message.TabId
                    }, video);
                }

                return true;
            }
            catch { }
            return false;
        }

        private static void HandleDashAudio(DashInfo info, Message message)
        {
            try
            {
                var size = info.Length;
                Log.Debug("Itag: " + info.ITag + " " + info.ITag);
                var name = FileHelper.GetFileName(new Uri(info.Url));
                var ext = Path.GetExtension(name);

                if (string.IsNullOrEmpty(ext))
                {
                    ext = info.Mime.Contains("webm") ? ".webm" : info.Mime.Contains("mp4") ? ".mp4" : "mkv";
                }

                var quality = ext.Substring(1)?.ToUpperInvariant();
                var displayText = $"[{quality} AUDIO] {(size > 0 ? FormattingHelper.FormatSize(size) : string.Empty)}";

                var video = new SingleSourceHTTPDownloadInfo
                {
                    Uri = info.Url,
                    Headers = info.Headers,
                    File = FileHelper.SanitizeFileName(message.File ?? FileHelper.GetFileName(new Uri(message.Url))) + ext,
                    Cookies = info.Cookies,
                    ContentLength = size,
                    ContentType = info.Mime
                };

                ApplicationContext.VideoTracker.AddVideoNotification(new StreamingVideoDisplayInfo
                {
                    Quality = displayText,
                    Size = size,
                    CreationTime = DateTime.Now,
                    TabUrl = message.TabUrl,
                    TabId = message.TabId
                }, video);
            }
            catch (Exception ex)
            {
                Log.Debug(ex, ex.Message);
            }
        }

        private static DualSourceHTTPDownloadInfo CreateDualSourceHTTPDownloadInfo(DashInfo info1, DashInfo info2, Message message)
        {
            DashInfo video, audio;
            if (info1.IsVideo)
            {
                video = info1;
                audio = info2;
            }
            else
            {
                video = info2;
                audio = info1;
            }
            return new DualSourceHTTPDownloadInfo
            {
                Uri1 = video.Url,
                Uri2 = audio.Url,
                Headers1 = video.Headers,
                Headers2 = audio.Headers,
                File = FileHelper.SanitizeFileName(message.File ?? FileHelper.GetFileName(new Uri(message.Url))) + ".mkv",
                Cookies1 = video.Cookies,
                Cookies2 = audio.Cookies,
                ContentLength = video.Length + audio.Length
            };
        }

        internal static void ProcessNormalVideo(Message message)
        {
            if (NetworkHelper.IsRefererSkipped(message.GetRequestHeaderFirstValue("Referer")))
            {
                Log.Debug($"Skipping url:{message.Url} as it seems a media fragment");
                return;
            }

            var file = (message.File ?? FileHelper.GetFileName(new Uri(message.Url)));
            var type = message.GetResponseHeaderFirstValue("Content-Type")?.ToLowerInvariant() ?? string.Empty;
            var len = message.GetContentLength();
            var url = message.Url.ToLowerInvariant();
            if (string.IsNullOrEmpty(file))
            {
                file = FileHelper.GetFileName(new Uri(message.Url));
            }
            string ext;
            if (type.Contains("video/mp4"))
            {
                ext = "mp4";
            }
            else if (type.Contains("video/x-flv"))
            {
                ext = "flv";
            }
            else if (type.Contains("video/webm"))
            {
                ext = "mkv";
            }
            else if (type.Contains("matroska") || type.Contains("mkv"))
            {
                ext = "mkv";
            }
            else if (type.Equals("audio/mpeg") || type.Contains("audio/mp3"))
            {
                ext = "mp3";
            }
            else if (type.Contains("audio/aac"))
            {
                ext = "aac";
            }
            else if (type.Contains("audio/mp4"))
            {
                ext = "m4a";
            }
            else if (url.Contains(".mp4"))
            {
                ext = "mp4";
            }
            else if (url.Contains(".mkv"))
            {
                ext = "mkv";
            }
            else if (url.Contains(".ts"))
            {
                ext = "ts";
            }
            else
            {
                return;
            }

            var video = new SingleSourceHTTPDownloadInfo
            {
                Uri = message.Url,
                Headers = message.RequestHeaders,
                File = FileHelper.SanitizeFileName(file) + "." + ext,
                Cookies = message.Cookies,
                ContentLength = len
            };

            long size = 0L;
            var clHeader = message.GetResponseHeaderFirstValue("Content-Length");
            if (!string.IsNullOrEmpty(clHeader) && long.TryParse(clHeader, out var parsedSize))
            {
                size = parsedSize;
            }
            else if (len > 0)
            {
                size = len;
            }
            var displayText = $"[{ext.ToUpperInvariant()}] {(size > 0 ? FormattingHelper.FormatSize(size) : string.Empty)}";
            ApplicationContext.VideoTracker.AddVideoNotification(new StreamingVideoDisplayInfo
            {
                Quality = displayText,
                Size = size,
                CreationTime = DateTime.Now,
                TabId = message.TabId
            }, video);
        }

        public static bool IsNormalVideo(int itag)
        {
            return ((itag > 4 && itag < 79) || (itag > 81 && itag < 86) || (itag > 99 && itag < 103));
        }

        private static bool AddIfNew(DashInfo info, List<DashInfo> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var di = list[i];
                if (di.Length == info.Length && di.ID == info.ID)
                {
                    return false;
                }
            }
            list.Add(info);
            return true;
        }

        internal static bool IsHLS(string contentType)
        {
            foreach (var key in new string[] { "mpegurl", ".m3u8", "m3u8" })
            {
                if (contentType.Contains(key))
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool IsHLSUrl(string url)
        {
            return url?.ToLowerInvariant().Contains(".m3u8") ?? false;
        }

        internal static bool IsDASH(string contentType)
        {
            foreach (var key in new string[] { "dash" })
            {
                if (contentType.Contains(key))
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool IsDASHUrl(string url)
        {
            return url?.ToLowerInvariant().Contains(".mpd") ?? false;
        }

        internal static bool IsYtFormat(string? contentType, string? url = null)
        {
            if (string.IsNullOrEmpty(contentType)) return false;
            if (!contentType!.ToLowerInvariant().Contains("application/json")) return false;
            // application/json alone matches every autocomplete/telemetry API —
            // only treat it as a YouTube player response on YouTube-ish hosts.
            if (string.IsNullOrEmpty(url)) return false;
            var low = url.ToLowerInvariant();
            return low.Contains("youtube.com") || low.Contains("youtu.be") ||
                   low.Contains("googlevideo.com");
        }

        public static bool AddToQueue(DashInfo info)
        {
            lock (lockObject)
            {
                if (videoQueue.Count > 32)
                {
                    videoQueue.RemoveAt(0);
                }
                if (audioQueue.Count > 32)
                {
                    audioQueue.RemoveAt(0);
                }
                if (info.IsVideo)
                {
                    return AddIfNew(info, videoQueue);
                }
                else
                {
                    return AddIfNew(info, audioQueue);
                }
            }
        }

        public static DashInfo GetDASHPair(DashInfo info)
        {
            lock (lockObject)
            {
                if (info.IsVideo)
                {
                    if (audioQueue.Count < 1)
                        return null;
                    for (int i = audioQueue.Count - 1; i >= 0; i--)
                    {
                        var di = audioQueue[i];
                        if (di.ID == info.ID)
                        {
                            return di;
                        }
                    }
                }
                else
                {
                    if (videoQueue.Count < 1)
                        return null;
                    for (int i = videoQueue.Count - 1; i >= 0; i--)
                    {
                        var di = videoQueue[i];
                        if (di.ID == info.ID)
                        {
                            if (lastVid?.Length == di.Length)
                            {
                                return null;
                            }
                            lastVid = di;
                            return di;
                        }
                    }
                }
                return null;
            }
        }

        // Largest manifest body read into memory. Playlists are text; anything larger
        // is not a manifest and is rejected rather than buffered.
        private const int MaxManifestChars = 32 * 1024 * 1024;

        internal static string? DownloadManifest(Message message)
        {
            try
            {
                using var http = HttpClientFactory.NewHttpClient(null);
                http.Timeout = TimeSpan.FromSeconds(Config.Instance.NetworkTimeout);

                var acceptHeaderAdded = false;
                var headers = new Dictionary<string, List<string>>();

                foreach (var header in message.RequestHeaders)
                {
                    headers[header.Key] = header.Value;
                    if (header.Key.ToLowerInvariant() == "accept")
                    {
                        acceptHeaderAdded = true;
                    }
                }

                if (!acceptHeaderAdded)
                {
                    headers["Accept"] = new List<string> { "*/*" };
                }

                byte[]? body = null;
                if (message.RequestBody != null)
                {
                    body = Convert.FromBase64String(message.RequestBody);
                }

                var request = "POST" == message.RequestMethod ?
                    http.CreatePostRequest(new Uri(message.Url), headers, message.Cookies, null, body) :
                    http.CreateGetRequest(new Uri(message.Url), headers, message.Cookies, null);

                using var response = http.Send(request);
                Log.Debug("Downloading manifest response: " + response.StatusCode);
                if (response.StatusCode != System.Net.HttpStatusCode.OK)
                {
                    return null;
                }

                // Manifests are read straight into memory: the old temp-file path left a
                // /tmp file behind on every DASH/HLS/Youtube capture and /tmp is tmpfs
                // (RAM) on Fedora, so those leftovers were pinned memory.
                using var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8);
                var buffer = new char[8192];
                var text = new StringBuilder();
                int read;
                while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
                {
                    text.Append(buffer, 0, read);
                    if (text.Length > MaxManifestChars)
                    {
                        Log.Debug("Manifest too large, ignoring: " + message.Url);
                        return null;
                    }
                }
                Log.Debug("Downloaded manifest: " + message.Url + " (" + text.Length + " chars)");
                return text.ToString();
            }
            catch (Exception e) { Log.Debug(e, "Error"); }

            return null;
        }

        // IsMediaFragment and AddToSkippedRefererList have been moved to NetworkHelper

        // ProcessYoutubeTab has been renamed to ProcessMediaTab for multi-site yt-dlp support
        public static bool IsYdlSupportedUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            try
            {
                var host = new Uri(url).Host;
                if (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
                {
                    host = host.Substring(4);
                }
                return SupportedYdlDomains.Any(d => host.Equals(d, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase));
            }
            catch { return false; }
        }

        public static void ProcessMediaTab(string url, string tabId)
        {
            if (!IsYdlSupportedUrl(url))
                return;
            if (NetworkHelper.IsNoiseUrl(url))
                return;

            // Build a dedup key — strip query params after the video ID for YouTube,
            // or strip fragment/trailing-junk for other sites
            string key = url;
            var vIndex = url.IndexOf("v=");
            if (vIndex > 0)
            {
                // YouTube: key = everything up to the first & after v=
                var amp = url.IndexOf('&', vIndex);
                if (amp > 0) key = url.Substring(0, amp);
            }
            else
            {
                // Non-YouTube: strip fragment and trailing query noise
                var hashIdx = url.IndexOf('#');
                if (hashIdx > 0) key = url.Substring(0, hashIdx);
            }

            if (lastProcessedYtUrl == key) return;
            lastProcessedYtUrl = key;

            new Thread(() =>
            {
                try
                {
                    ApplicationContext.VideoTracker.OnMediaFetchStarted(url);

                    List<YDLVideoEntry>? items = null;
                    lock (ydlCache)
                    {
                        if (ydlCache.TryGetValue(key, out var cached) && (DateTime.Now - cached.Timestamp).TotalMinutes < 5)
                        {
                            items = cached.Result;
                        }
                    }

                    if (items == null)
                    {
                        var ydl = new YDLProcess
                        {
                            Uri = new Uri(url),
                        };
                        // A lookup beyond the concurrency limit waits, but not forever:
                        // a page surfed past should not leave a thread parked for minutes
                        if (!ydlGate.Wait(TimeSpan.FromSeconds(30)))
                        {
                            Log.Debug("yt-dlp lookups saturated, skipping: " + url);
                            ApplicationContext.VideoTracker.OnMediaFetchCompleted(url);
                            return;
                        }
                        try
                        {
                            ydl.Start();
                            items = YDLOutputParser.Parse(ydl.JsonOutputFile);
                        }
                        finally
                        {
                            // The JSON is only needed for the parse above; leaving it in
                            // the temp directory leaks RAM on tmpfs-backed /tmp
                            ydl.DeleteOutputFile();
                            ydlGate.Release();
                        }

                        if (items != null && items.Count > 0)
                        {
                            lock (ydlCache)
                            {
                                if (ydlCache.Count >= MaxYdlCacheEntries)
                                {
                                    var oldest = ydlCache.OrderBy(kv => kv.Value.Timestamp)
                                        .Select(kv => kv.Key).FirstOrDefault();
                                    if (oldest != null) ydlCache.Remove(oldest);
                                }
                                ydlCache[key] = (DateTime.Now, items);
                            }
                        }
                    }
                    if (items != null && items.Count > 0)
                    {
                        lock (ApplicationContext.CoreService)
                        {
                            var addedQualities = new HashSet<string>();
                            foreach (var entry in items)
                            {
                                foreach (var fmt in entry.Formats)
                                {
                                    if (fmt.Height != null)
                                    {
                                        var qualityKey = fmt.Height + "p";
                                        if (!addedQualities.Contains(qualityKey))
                                        {
                                            addedQualities.Add(qualityKey);
                                            
                                            var displayInfo = new StreamingVideoDisplayInfo
                                            {
                                                Quality = $"[{fmt.FileExt?.ToUpperInvariant()}] {qualityKey}",
                                                CreationTime = DateTime.Now,
                                                TabId = tabId
                                            };
                                            
                                            var file = FileHelper.SanitizeFileName(entry.Title) + "." + fmt.FileExt;
                                            
                                            if (fmt.YDLEntryType == YDLEntryType.Http)
                                            {
                                                ApplicationContext.VideoTracker.AddVideoNotification(displayInfo, new SingleSourceHTTPDownloadInfo { Uri = fmt.VideoUrl, File = file });
                                            }
                                            else if (fmt.YDLEntryType == YDLEntryType.Dash)
                                            {
                                                ApplicationContext.VideoTracker.AddVideoNotification(displayInfo, new DualSourceHTTPDownloadInfo { Uri1 = fmt.VideoUrl, Uri2 = fmt.AudioUrl, File = file });
                                            }
                                            else if (fmt.YDLEntryType == YDLEntryType.Hls)
                                            {
                                                ApplicationContext.VideoTracker.AddVideoNotification(displayInfo, new MultiSourceHLSDownloadInfo { VideoUri = fmt.VideoUrl, AudioUri = fmt.AudioUrl, File = file });
                                            }
                                            else if (fmt.YDLEntryType == YDLEntryType.MpegDash)
                                            {
                                                var baseUri = !string.IsNullOrEmpty(fmt.FragmentBaseUrl) && Uri.TryCreate(fmt.FragmentBaseUrl, UriKind.Absolute, out var bUri) ? bUri : null;
                                                var vSegs = fmt.VideoFragments?.Where(x => !string.IsNullOrEmpty(x.Path))
                                                    .Select(x => Uri.TryCreate(x.Path, UriKind.Absolute, out var aUri) ? aUri : (baseUri != null && Uri.TryCreate(baseUri, x.Path, out var rUri) ? rUri : null))
                                                    .Where(u => u != null).Select(u => u!).ToList();
                                                var aSegs = fmt.AudioFragments?.Where(x => !string.IsNullOrEmpty(x.Path))
                                                    .Select(x => Uri.TryCreate(x.Path, UriKind.Absolute, out var aUri) ? aUri : (baseUri != null && Uri.TryCreate(baseUri, x.Path, out var rUri) ? rUri : null))
                                                    .Where(u => u != null).Select(u => u!).ToList();

                                                ApplicationContext.VideoTracker.AddVideoNotification(displayInfo, new MultiSourceDASHDownloadInfo
                                                {
                                                    VideoSegments = vSegs,
                                                    AudioSegments = aSegs,
                                                    AudioFormat = fmt.AudioFormat != null ? "." + fmt.AudioFormat : null,
                                                    VideoFormat = fmt.VideoFormat != null ? "." + fmt.VideoFormat : null,
                                                    Url = fmt.VideoUrl,
                                                    File = file
                                                });
                                            }
                                        }
                                    }
                                    else if (!string.IsNullOrEmpty(fmt.AudioCodec) || !string.IsNullOrEmpty(fmt.AudioUrl) ||
                                             fmt.FileExt?.ToLowerInvariant() == "m4a" || fmt.FileExt?.ToLowerInvariant() == "webm" || fmt.FileExt?.ToLowerInvariant() == "mp3")
                                    {
                                        var audioExt = (fmt.FileExt ?? "m4a").ToLowerInvariant();
                                        var audioKey = "audio_" + audioExt;
                                        if (!addedQualities.Contains(audioKey))
                                        {
                                            addedQualities.Add(audioKey);
                                            var abrText = !string.IsNullOrEmpty(fmt.Abr) ? $" {fmt.Abr}kbps" : string.Empty;
                                            var displayInfo = new StreamingVideoDisplayInfo
                                            {
                                                Quality = $"[{audioExt.ToUpperInvariant()} AUDIO]{abrText}",
                                                CreationTime = DateTime.Now,
                                                TabId = tabId
                                            };
                                            var file = FileHelper.SanitizeFileName(entry.Title) + "." + audioExt;

                                            if (fmt.YDLEntryType == YDLEntryType.Http || fmt.YDLEntryType == YDLEntryType.Dash)
                                            {
                                                ApplicationContext.VideoTracker.AddVideoNotification(displayInfo, new SingleSourceHTTPDownloadInfo
                                                {
                                                    Uri = fmt.AudioUrl ?? fmt.VideoUrl,
                                                    File = file,
                                                    ContentType = $"audio/{audioExt}",
                                                    ConvertToMp3 = true
                                                });
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    ApplicationContext.VideoTracker.OnMediaFetchCompleted(url);
                }
                catch (Exception ex)
                {
                    Log.Debug(ex, "Failed to parse youtube via ydl on tab update");
                    // Reset dedup key so next visit retries the yt-dlp call
                    lastProcessedYtUrl = string.Empty;
                    ApplicationContext.VideoTracker.OnMediaFetchCompleted(url);
                }
            })
            {
                // A lookup must never keep the process alive on quit
                IsBackground = true
            }.Start();
        }

        // ComputeHash has been moved to NetworkHelper

        public static readonly Dictionary<Int32, string> Itags = new()
        {
            [5] = "240p",
            [133] = "240p",
            [6] = "270p",
            [134] = "360p",
            [135] = "480p",
            [136] = "720p",
            [264] = "1440p",
            [137] = "1080p",
            [266] = "2160p",
            [139] = "Low bitrate",
            [140] = "Med bitrate",
            [13] = "Small",
            [141] = "Hi  bitrate",
            [271] = "1440p",
            [272] = "2160p",
            [17] = "144p",
            [18] = "360p",
            [22] = "720p",
            [278] = "144p",
            [160] = "144p",
            [34] = "360p",
            [35] = "480p",
            [36] = "240p",
            [37] = "1080p",
            [38] = "1080p",
            [167] = "360p",
            [168] = "480p",
            [169] = "720p",
            [170] = "1080p",
            [298] = "720p",
            [43] = "360p",
            [171] = "Med bitrate",
            [299] = "2160p",
            [44] = "480p",
            [172] = "Hi  bitrate",
            [45] = "720p",
            [46] = "1080p",
            [302] = "720p",
            [303] = "1080p",
            [308] = "1440p",
            [313] = "2160p",
            [59] = "480p",
            [315] = "2160p",
            [78] = "480p",
            [82] = "360p 3D",
            [83] = "480p 3D",
            [84] = "720p 3D",
            [85] = "1080p 3D",
            [218] = "480p",
            [219] = "480p",
            [100] = "360p 3D",
            [101] = "480p 3D",
            [102] = "720p 3D",
            [242] = "240p",
            [243] = "360p",
            [244] = "480p",
            [245] = "480p",
            [246] = "480p",
            [247] = "720p",
            [248] = "1080p"
        };
    }

    class DashInfo
    {
        public string Url;
        public long Length;
        public bool IsVideo;
        public string ID;
        public int ITag;
        public string Mime;
        public Dictionary<string, List<string>> Headers;
        public string? Cookies;
    }
}
