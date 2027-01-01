using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Data;
using YifyCommon.Exceptions;
using YifyCommon.Collection;
using YifyCommon.Models.DataModels;
using YifyFileDownloader.Models.HelperModels;
using YifyCommon.Persistence;
using YifyFileDownloader.Services;
using YifyFileDownloader.Utilities;

namespace YifyFileDownloader.Forms
{
    public partial class YTS_Downloader : Form
    {
        private readonly IDbContextFactory<YTSDbContext> _contextFactory;
        private ILogger<YTS_Downloader> _logger;
        private ApiService _apiService;
        private bool mouseDown;
        private Point lastLocation;
        private int sleepSeconds;
        private int sleepMilliseconds;
        private int page;
        private readonly int startPage;

        public YTS_Downloader(IDbContextFactory<YTSDbContext> contextFactory, ILogger<YTS_Downloader> logger, ILogger<ApiService> serviceLogger, ApiSettings apiSettings)
        {
            InitializeComponent();
            rtbStatus.Text = "Ready to Start.";
            lblTitle.Text = "Yify Movies Downloader";
            _contextFactory = contextFactory;
            _logger = logger;
            _apiService = new ApiService(apiSettings, serviceLogger, contextFactory);
            FormClosed += (_, _) => _apiService.Dispose();

            sleepMilliseconds = apiSettings.SleepMilliseconds;
            sleepSeconds = Convert.ToInt32(Math.Ceiling(apiSettings.SleepMilliseconds / 1000f));
            page = startPage = apiSettings.Page;
        }

        private void btnDownload_Click(object sender, EventArgs e)
        {
            // Disable on the UI thread before starting the worker to prevent overlapping runs.
            btnDownload.Enabled = false;
            Task.Run(async () =>
            {
                try
                {
                    using var lease = new SqliteFileExecutionLock(_contextFactory).TryAcquire();
                    if (lease is null)
                    {
                        AddLineToTheTextbox("Another collection execution is already running.");
                        return;
                    }

                    var now = DateTime.UtcNow;
                    InstanceLogs instanceLog = new InstanceLogs
                    {
                        CreatedAt = now,
                        UpdatedAt = now,
                        IsSuccess = false
                    };

                    try
                    {
                        AddLineToTheTextbox("Download is going to start.");
                        _logger.LogInformation("Download is going to start.");

                        bool reachedLastRead = false;
                        while (!reachedLastRead)
                        {
                            _logger.LogInformation("API loop started.");
                            AddLineToTheTextbox($"Started calling API. Page {page}.");

                            var (apiResponse, committed) = await _apiService.CollectPageAsync(page, now);
                            AddLineToTheTextbox($"Page {page} saved: {committed.Movies} movies and {committed.Torrents} torrents.");

                            // Wait the configured delay before the next page.
                            reachedLastRead = !apiResponse.HasMore;
                            if (reachedLastRead) break;
                            page = checked(page + 1);
                            _logger.LogInformation($"Going to sleep for {sleepSeconds} seconds.");
                            AddLineToTheTextbox($"Going to sleep for {sleepSeconds} seconds.");
                            await Task.Delay(sleepMilliseconds);
                        }

                        _logger.LogInformation("Download finished. Data is upto-date.");

                        page = startPage;
                        instanceLog.IsSuccess = reachedLastRead;
                        AddLineToTheTextbox("Download finished. Data is upto-date.");
                        Dialog.ShowMessage(Utility.TitleSuccess, "Download finished.", Dialog.Type.Information);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError($"Error while trying to download data.");
                        _logger.LogError("Collection failed ({ErrorType}).", ex.GetType().Name);
                        AddLineToTheTextbox(ex is ApiException ? ex.Message : "Collection failed; check the log.");
                        page = startPage;
                        instanceLog.UpdatedAt = DateTime.UtcNow;
                        Dialog.ShowMessage(Utility.TitleError, "An error occurred while downloading data. Please try again or check log files.", Dialog.Type.Error);
                    }

                    try
                    {
                        instanceLog.UpdatedAt = DateTime.UtcNow;
                        _logger.LogInformation("Saving instance log.");
                        await SaveInstanceLog(instanceLog);
                        _logger.LogInformation("Intance log saved.");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError($"Error saving instance log.");
                        _logger.LogError("Instance logging failed ({ErrorType}).", ex.GetType().Name);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError("Unable to obtain or release the collection lock ({ErrorType}).", ex.GetType().Name);
                    AddLineToTheTextbox("Collection lock unavailable. Check the configured database and log files.");
                }
                finally
                {
                    btnDownload.PerformSafely(() => btnDownload.Enabled = true);
                }
            });
        }

        private void AddLineToTheTextbox(string line)
        {
            rtbStatus.PerformSafely(() => {
                string message = $"{line}{Environment.NewLine}{rtbStatus.Text}";

                if (message.Length > rtbStatus.MaxLength)
                {
                    message = $"Maximum length reached for textbox. Clearing it.";
                    message = $"{line}{Environment.NewLine}{message}";
                }

                rtbStatus.Text = message;
            });
        }

        private async Task SaveInstanceLog(InstanceLogs log)
        {
            await using var context = await _contextFactory.CreateDbContextAsync();
            await context.AddAsync(log);
            await context.SaveChangesAsync();
        }

        /// <summary>
        /// Helper method to determin if invoke required, if so will rerun method on correct thread.
        /// if not do nothing.
        /// </summary>
        /// <param name="c">Control that might require invoking</param>
        /// <param name="a">action to preform on control thread if so.</param>
        /// <returns>true if invoke required</returns>
        public bool ControlInvokeRequired(Control c, Action a)
        {
            if (c.InvokeRequired) c.Invoke(new MethodInvoker(delegate () { a(); }));
            else return false;

            return true;
        }

        private void btnMinimize_Click(object sender, EventArgs e)
        {
            this.WindowState = FormWindowState.Minimized;
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            var confirmation = MessageBox.Show("Do you really want to exit?", "Close", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirmation == DialogResult.Yes)
            {
                this.Close();
            }
        }

        private void YTS_Downloader_MouseDown(object sender, MouseEventArgs e)
        {
            mouseDown = true;
            lastLocation = e.Location;
        }

        private void YTS_Downloader_MouseMove(object sender, MouseEventArgs e)
        {
            if (mouseDown)
            {
                this.Location = new Point(
                    (this.Location.X - lastLocation.X) + e.X, (this.Location.Y - lastLocation.Y) + e.Y);

                this.Update();
            }
        }

        private void YTS_Downloader_MouseUp(object sender, MouseEventArgs e)
        {
            mouseDown = false;
        }
    }
}
