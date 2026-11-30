using System.CommandLine;
using Simply.Core.Store;

namespace Simply.Cli.Commands;

/// <summary>
/// The <c>simply pull</c> command, which downloads the models of the catalog and verifies them.
/// </summary>
internal static class PullCommand
{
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
            Description = "Download every model of the catalog. Derived models, which llama.cpp generates, are only verified when they are on disk.",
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
        pull.SetAction(async (parseResult, cancellationToken) =>
        {
            ModelStore store;
            try
            {
                store = ModelStore.Locate();
            }
            catch (ModelStoreException exception)
            {
                await Console.Error.WriteLineAsync(exception.Message).ConfigureAwait(false);
                return ExitCodes.Failure;
            }

            using var downloader = new ModelDownloader();
            return await RunAsync(
                ModelCatalog.Default,
                store,
                downloader,
                parseResult.GetValue(model),
                parseResult.GetValue(all),
                Console.Out,
                Console.Error,
                interactive: !Console.IsErrorRedirected,
                cancellationToken).ConfigureAwait(false);
        });
        return pull;
    }

    /// <summary>
    /// Pulls one model, or the whole catalog, into a models directory.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="store">The models directory.</param>
    /// <param name="downloader">Downloads and verifies the models.</param>
    /// <param name="reference">The model to pull, as <c>&lt;name&gt;:&lt;tag&gt;</c>, or <see langword="null"/> with <paramref name="all"/>.</param>
    /// <param name="all">Whether to pull every model of the catalog.</param>
    /// <param name="output">Where the result of each model is written.</param>
    /// <param name="error">Where the progress and the problems are written.</param>
    /// <param name="interactive">Whether <paramref name="error"/> is a terminal that can redraw a line.</param>
    /// <param name="cancellationToken">Cancels the pull; a partial download stays on disk.</param>
    /// <returns>
    /// The exit code: <c>1</c> if a model could not be pulled, <c>130</c> if cancelled, otherwise <c>0</c>. With
    /// <paramref name="all"/>, a derived model that is not on disk is reported but is not a failure.
    /// </returns>
    internal static async Task<int> RunAsync(
        ModelCatalog catalog,
        ModelStore store,
        ModelDownloader downloader,
        string? reference,
        bool all,
        TextWriter output,
        TextWriter error,
        bool interactive,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ModelEntry> models;
        try
        {
            models = all ? catalog.Models : [catalog.Find(reference!)];
        }
        catch (ModelStoreException exception)
        {
            await error.WriteLineAsync(exception.Message).ConfigureAwait(false);
            return ExitCodes.Failure;
        }

        int failures = 0;
        foreach (var entry in models)
        {
            // Whoever pulls the whole catalog may not have llama.cpp, which generates the derived models.
            if (all && entry.IsDerived && !File.Exists(store.GetPath(entry)))
            {
                await error.WriteLineAsync($"Skipping {entry.Reference}, which is not on disk. {entry.HowToObtain}").ConfigureAwait(false);
                continue;
            }

            var progress = new ModelProgress(entry.Reference, error, interactive);
            try
            {
                var outcome = await downloader.PullAsync(entry, store, progress, cancellationToken).ConfigureAwait(false);
                progress.Complete();
                await output.WriteLineAsync(Describe(entry, outcome, store)).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                progress.Complete();
                await error.WriteLineAsync(
                    $"Cancelled. Run 'simply pull {entry.Reference}' again to resume the download.").ConfigureAwait(false);
                return ExitCodes.Cancelled;
            }
            catch (Exception exception) when (exception is ModelStoreException or IOException or UnauthorizedAccessException)
            {
                progress.Complete();
                await error.WriteLineAsync(exception.Message).ConfigureAwait(false);
                failures++;
            }
        }

        return failures == 0 ? ExitCodes.Success : ExitCodes.Failure;
    }

    private static string Describe(ModelEntry entry, DownloadOutcome outcome, ModelStore store) => outcome switch
    {
        DownloadOutcome.UpToDate => $"{entry.Reference} is up to date: {store.GetPath(entry)}",
        DownloadOutcome.Replaced => $"{entry.Reference} did not match the catalog and was downloaded again: {store.GetPath(entry)}",
        _ => $"{entry.Reference} downloaded and verified: {store.GetPath(entry)}",
    };
}
