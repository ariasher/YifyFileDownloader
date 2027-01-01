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

                        var apiResponse = await _apiService.GetApiMoviesResponse(page);
                        _logger.LogInformation($"API response received for page {page}.");

                        List<MovieDetails> movieDetails = MapApiData(apiResponse, now);
                        _logger.LogInformation($"API response mapped for page {page}.");
                        _logger.LogInformation($"Saving details to the DB.");

                        await using (var context = await _contextFactory.CreateDbContextAsync())
                        {
                            await context.AddRangeAsync(movieDetails);
                            await context.SaveChangesAsync();
                        }
                        _logger.LogInformation($"Saved details to the DB.");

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

        private List<MovieDetails> MapApiData(ExternalMoviePage moviesResponse, DateTime instanceTime)
        {
            List<MovieDetails> movies = new();

            foreach (var movie in moviesResponse.Movies)
            {
                if (movie.Torrents == null || movie.Torrents.Count == 0)
                {
                    _logger.LogInformation($"No torrent for movie {movie.Id} - {movie.Title}.");
                    continue;
                }

                var movieDetails = new MovieDetails();
                movieDetails.Title = movie.Title ?? throw new ApiException("Missing movie Title.");
                movieDetails.EnglishTitle = movie.EnglishTitle ?? throw new ApiException("Missing movie EnglishTitle.");
                movieDetails.Genres = string.Join(",", movie.Genres ?? new List<string>());
                movieDetails.CreatedAt = instanceTime;
                movieDetails.ImdbCode = movie.ImdbCode ?? throw new ApiException("Missing movie ImdbCode.");
                movieDetails.Language = movie.Language ?? throw new ApiException("Missing movie Language.");
                movieDetails.LongTitle = movie.LongTitle ?? throw new ApiException("Missing movie LongTitle.");
                movieDetails.MId = movie.Id ?? throw new ApiException("Missing external ID.");
                movieDetails.Rating = movie.Rating ?? throw new ApiException("Missing rating.");
                movieDetails.Runtime = movie.Runtime ?? throw new ApiException("Missing runtime.");
                movieDetails.UpdatedAt = instanceTime;
                movieDetails.Url = movie.Url ?? throw new ApiException("Missing movie Url.");
                movieDetails.Year = movie.Year ?? throw new ApiException("Missing release year.");

                movieDetails.Torrents = new List<TorrentDetails>();

                foreach (var torrent in movie.Torrents)
                {
                    var torrentDetails = new TorrentDetails
                    {
                        CreatedAt = instanceTime,
                        Hash = torrent.Hash ?? throw new ApiException("Missing torrent Hash."),
                        Quality = torrent.Quality ?? throw new ApiException("Missing torrent Quality."),
                        Type = torrent.Type ?? throw new ApiException("Missing torrent Type."),
                        UpdatedAt = instanceTime,
                        URL = torrent.Url ?? throw new ApiException("Missing torrent Url.")
                    };

                    movieDetails.Torrents.Add(torrentDetails);
                }

                movies.Add(movieDetails);
            }

            return movies;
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
