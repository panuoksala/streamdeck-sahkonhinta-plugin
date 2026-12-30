using Microsoft.Extensions.Logging;
using StreamDeckSahkonhinta.Models;
using StreamDeckSahkonhinta.Services;
using StreamDeckLib;
using StreamDeckLib.Messages;
using System;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;

namespace StreamDeckSahkonhinta
{
    [ActionUuid(Uuid = "net.oksala.sahkonhinta.price")]
    [SupportedOSPlatform("windows")]
    public class SahkonhintaPriceAction : BaseAction
    {
        /// <summary>Shortest wait before an automatic retry after a failed fetch (the API allows about 1 request/minute).</summary>
        private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(60);

        // Every key gets its own action instance, so the prices are shared to fetch them only once.
        private static readonly SemaphoreSlim _fetchLock = new SemaphoreSlim(1, 1);
        private static PriceWindow _cache;
        private static DateTimeOffset _lastFailureUtc;
        private static string _lastError = string.Empty;

        private readonly ElectricPriceService _service;

        public SahkonhintaPriceAction()
        {
            _service = new ElectricPriceService(Logger);
        }

        public override async Task UpdateDisplay(StreamDeckEventPayload args)
        {
            await RefreshAndRender(args.context, forceRefresh: false);
        }

        public override async Task OnTap(StreamDeckEventPayload args)
        {
            // Any press immediately reloads the current price + next 4 hours.
            if (await RefreshAndRender(args.context, forceRefresh: true))
            {
                await Manager.ShowOkAsync(args.context);
            }
            else
            {
                await Manager.ShowAlertAsync(args.context);
            }
        }

        public override async Task OnLongPress(StreamDeckEventPayload args)
        {
            await OnTap(args);
        }

        public override async Task OnError(StreamDeckEventPayload args, Exception ex)
        {
            try
            {
                SettingsModel.ErrorMessage = ex.Message;

                await Manager.ShowAlertAsync(args.context);

                // Only fall back to the "unknown" icon if we have never had a good price to show.
                if (_cache == null)
                {
                    await SetImageFromTempFileAsync(args.context, IconRenderer.RenderUnknownIconFile());
                }

                await Manager.SetSettingsAsync(args.context, SettingsModel);
            }
            catch (Exception handlingException)
            {
                Logger.LogError(handlingException, $"Failed to handle error: {ex.Message}");
            }
        }

        /// <summary>Draws the key. Returns false if the latest fetch failed or there is no current price.</summary>
        private async Task<bool> RefreshAndRender(string context, bool forceRefresh)
        {
            try
            {
                var window = await GetPriceWindowAsync(forceRefresh);
                var currentEntry = window?.GetCurrentEntry(DateTimeOffset.UtcNow);
                var price = currentEntry?.CentsPerKwh;

                if (price.HasValue)
                {
                    var color = _service.GetPriceStatusColor(price, SettingsModel) ?? IconRenderer.UnknownColor;
                    var iconPath = IconRenderer.RenderPriceIconFile(price.Value.ToString("F2"), string.Empty, color);
                    await SetImageFromTempFileAsync(context, iconPath);
                }
                else
                {
                    // Show "--" rather than leaving the key without any value.
                    await SetImageFromTempFileAsync(context, IconRenderer.RenderUnknownIconFile());
                }

                // The price/unit are baked into the icon itself, so no title overlay is used.
                await Manager.SetTitleAsync(context, string.Empty);

                SettingsModel.ErrorMessage = _lastError;
                await Manager.SetSettingsAsync(context, SettingsModel);

                return price.HasValue && _lastError.Length == 0;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Failed to update price.");

                // Keep showing the last known good price/icon; only surface the error.
                SettingsModel.ErrorMessage = ex.Message;
                await Manager.SetSettingsAsync(context, SettingsModel);

                return false;
            }
        }

        /// <summary>
        /// Returns the shared prices, fetching them when due. A failed fetch keeps the previous
        /// prices, records the error and is not retried automatically for <see cref="RetryDelay"/>.
        /// </summary>
        private async Task<PriceWindow> GetPriceWindowAsync(bool forceRefresh)
        {
            await _fetchLock.WaitAsync();
            try
            {
                var now = DateTimeOffset.UtcNow;
                var due = _cache == null || _cache.IsRefreshDue(now);
                var backingOff = now - _lastFailureUtc < RetryDelay;

                if (forceRefresh || (due && !backingOff))
                {
                    try
                    {
                        var window = await _service.FetchPriceWindowAsync();
                        if (window.GetCurrentEntry(now) == null)
                        {
                            throw new InvalidOperationException("The price service returned no price for the current time.");
                        }

                        _cache = window;
                        _lastError = string.Empty;
                    }
                    catch (Exception ex)
                    {
                        Logger.LogError(ex, "Failed to fetch prices.");
                        _lastFailureUtc = now;
                        _lastError = ex.Message;
                    }
                }

                return _cache;
            }
            finally
            {
                _fetchLock.Release();
            }
        }

        /// <summary>
        /// Sends the icon at <paramref name="iconPath"/> to the given context, then deletes the
        /// temporary file (StreamDeckLib's SetImageAsync reads the image from disk rather than
        /// accepting an inline data URI, so icons are rendered to a temp PNG file first).
        /// </summary>
        private async Task SetImageFromTempFileAsync(string context, string iconPath)
        {
            try
            {
                await Manager.SetImageAsync(context, iconPath);
            }
            finally
            {
                try
                {
                    System.IO.File.Delete(iconPath);
                }
                catch (Exception ex)
                {
                    Logger.LogWarning(ex, "Failed to delete temporary icon file {IconPath}", iconPath);
                }
            }
        }
    }
}
