using System.CommandLine;
using Simply.Core.Store;

namespace Simply.Cli.Commands;

/// <summary>
/// The <c>simply pull</c> command, which downloads the models of the catalog and verifies them.
/// </summary>
internal static class PullCommand
{
    /// <summary>
    /// The exit code after Ctrl+C, as a shell reports a process stopped by SIGINT.
    /// </summary>
    private const int CancelledExitCode = 130;

    /// <summary>
    /// Creates the command.
    /// </summary>
    /// <returns>The <c>pull</c> command.</returns>
    internal static Command Create()
    {
        var model = new Argument<string?>("model")
        {
            Description = "The model to download, as <name>:<tag>, such as qwen2.5-0.5b-instruct:q4_0. Run 'simply list' to see the catalog.",
            Arity = ArgumentArity.ZeroOrOne,
        };
        model.Validators.Add(result =>
        {
            // An optional argument takes any token, so an unknown option would otherwise be read as a model.
            if (result.GetValueOrDefault<string?>() is { } value && value.StartsWith('-'))
            {
                result.AddError($"Unrecognized command or argument '{value}'.");
            }
        });
        var all = new Option<bool>("--all")
        {
            Description = "Download every model of the catalog.",
        };
        var pull = new Command(
            "pull",
            "Download a model of the catalog to the models directory and verify its size and SHA-256. " +
            "A model already there is only verified, and an interrupted download is resumed.")
        {
            model,
            all,
        };
        pull.Validators.Add(result =>
        {
            bool hasModel = result.GetValue(model) is not null;
            if (hasModel == result.GetValue(all))
            {
                result.AddError(hasModel
                    ? "Give either a model or --all, not both."
                    : "Give a model as <name>:<tag>, or --all to download the whole catalog.");
            }
        });
        pull.SetAction((parseResult, cancellationToken) =>
            RunAsync(parseResult.GetValue(model), parseResult.GetValue(all), cancellationToken));
        return pull;
    }

    private static async Task<int> RunAsync(string? reference, bool all, CancellationToken cancellationToken)
    {
        IReadOnlyList<ModelEntry> models;
        ModelStore store;
        try
        {
            models = all ? ModelCatalog.Default.Models : [ModelCatalog.Default.Find(reference!)];
            store = ModelStore.Locate();
        }
        catch (ModelStoreException exception)
        {
            await Console.Error.WriteLineAsync(exception.Message).ConfigureAwait(false);
            return 1;
        }

        using var downloader = new ModelDownloader();
        int failures = 0;
        foreach (var entry in models)
        {
            var progress = new PullProgress(entry.Reference, Console.Error, interactive: !Console.IsErrorRedirected);
            try
            {
                var outcome = await downloader.PullAsync(entry, store, progress, cancellationToken).ConfigureAwait(false);
                progress.Complete();
                await Console.Out.WriteLineAsync(Describe(entry, outcome, store)).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                progress.Complete();
                await Console.Error.WriteLineAsync(
                    $"Cancelled. Run 'simply pull {entry.Reference}' again to resume the download.").ConfigureAwait(false);
                return CancelledExitCode;
            }
            catch (Exception exception) when (exception is ModelStoreException or IOException or UnauthorizedAccessException)
            {
                progress.Complete();
                await Console.Error.WriteLineAsync(exception.Message).ConfigureAwait(false);
                failures++;
            }
        }

        return failures == 0 ? 0 : 1;
    }

    private static string Describe(ModelEntry entry, DownloadOutcome outcome, ModelStore store) => outcome switch
    {
        DownloadOutcome.UpToDate => $"{entry.Reference} is up to date: {store.GetPath(entry)}",
        DownloadOutcome.Replaced => $"{entry.Reference} did not match the catalog and was downloaded again: {store.GetPath(entry)}",
        _ => $"{entry.Reference} downloaded and verified: {store.GetPath(entry)}",
    };
}
