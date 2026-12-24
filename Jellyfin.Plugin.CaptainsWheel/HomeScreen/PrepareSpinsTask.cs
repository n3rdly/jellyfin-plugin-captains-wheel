using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.CaptainsWheel.HomeScreen;

/// <summary>
/// Scheduled task that prepares the spins of all accounts, including ones created since the last run.
/// </summary>
/// <remarks>
/// Jellyfin identifies a task by the full name of its class. Renaming or moving this one resets
/// the schedule that administrators have set for it.
/// </remarks>
public sealed class PrepareSpinsTask : IScheduledTask
{
    private readonly TileService _tileService;

    /// <summary>
    /// Initializes a new instance of the <see cref="PrepareSpinsTask"/> class.
    /// </summary>
    /// <param name="tileService">Instance of the <see cref="TileService"/> class.</param>
    public PrepareSpinsTask(TileService tileService)
    {
        _tileService = tileService;
    }

    /// <inheritdoc />
    public string Name => "Prepare Captain's Wheel spins";

    /// <inheritdoc />
    public string Key => "CaptainsWheelPrepareSpins";

    /// <inheritdoc />
    public string Description => "Makes the spinning wheel videos that TV apps play.";

    /// <inheritdoc />
    public string Category => Plugin.DisplayName;

    /// <inheritdoc />
    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
        => _tileService.PrepareAsync(null, cancellationToken);

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        return
        [
            new TaskTriggerInfo { Type = TaskTriggerInfoType.StartupTrigger },
            new TaskTriggerInfo { Type = TaskTriggerInfoType.IntervalTrigger, IntervalTicks = TimeSpan.TicksPerHour }
        ];
    }
}
