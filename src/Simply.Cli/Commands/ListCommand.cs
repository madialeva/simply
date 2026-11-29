using System.CommandLine;
using Simply.Core.Store;

namespace Simply.Cli.Commands;

/// <summary>
/// The <c>simply list</c> command, which lists the models of the catalog and whether they are downloaded.
/// </summary>
internal static class ListCommand
{
    /// <summary>
    /// Creates the command.
    /// </summary>
    /// <returns>The <c>list</c> command.</returns>
    internal static Command Create()
    {
        var verify = new Option<bool>("--verify")
        {
            Description = "Also compute the SHA-256 of each downloaded model and check it against the catalog, without downloading anything. " +
                "Exits with 1 if a model is damaged.",
        };
        var list = new Command(
            "list",
            "List the models of the catalog with their size and whether they are downloaded, judged by the size of their file.")
        {
            verify,
        };
        list.SetAction(async (parseResult, cancellationToken) =>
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

            return await RunAsync(
                ModelCatalog.Default,
                store,
                parseResult.GetValue(verify),
                Console.Out,
                Console.Error,
                interactive: !Console.IsErrorRedirected,
                cancellationToken).ConfigureAwait(false);
        });
        return list;
    }

    /// <summary>
    /// Writes the catalog with the state of each model in the models directory, verifying the downloaded ones if asked.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="store">The models directory.</param>
    /// <param name="verify">Whether to compute the SHA-256 of each downloaded model.</param>
    /// <param name="output">Where the table is written.</param>
    /// <param name="error">Where the progress of the verification and the damaged models are written.</param>
    /// <param name="interactive">Whether <paramref name="error"/> is a terminal that can redraw a line.</param>
    /// <param name="cancellationToken">Cancels the verification.</param>
    /// <returns>The exit code: <c>1</c> if a model is damaged, <c>130</c> if cancelled, otherwise <c>0</c>.</returns>
    internal static async Task<int> RunAsync(
        ModelCatalog catalog,
        ModelStore store,
        bool verify,
        TextWriter output,
        TextWriter error,
        bool interactive,
        CancellationToken cancellationToken)
    {
        var statuses = new string[catalog.Models.Count];
        var damaged = new List<ModelReference>();
        for (int i = 0; i < statuses.Length; i++)
        {
            var entry = catalog.Models[i];
            var state = store.GetState(entry);
            statuses[i] = state.ToString().ToLowerInvariant();
            if (!verify || state != ModelState.Downloaded)
            {
                continue;
            }

            var progress = new ModelProgress(entry.Reference, error, interactive);
            bool valid;
            try
            {
                valid = await store.VerifyAsync(entry, progress, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                progress.Complete();
                await error.WriteLineAsync("Cancelled.").ConfigureAwait(false);
                return ExitCodes.Cancelled;
            }

            progress.Complete();
            statuses[i] = valid ? "verified" : "damaged";
            if (!valid)
            {
                damaged.Add(entry.Reference);
            }
        }

        WriteTable(catalog, statuses, store, output);
        foreach (var reference in damaged)
        {
            await error.WriteLineAsync(
                $"{reference} does not match the catalog. Run 'simply pull {reference}' to download it again.").ConfigureAwait(false);
        }

        return damaged.Count == 0 ? ExitCodes.Success : ExitCodes.Failure;
    }

    private static void WriteTable(ModelCatalog catalog, string[] statuses, ModelStore store, TextWriter output)
    {
        string[][] rows =
        [
            ["MODEL", "SIZE", "STATUS"],
            .. catalog.Models.Select((entry, i) => new[] { entry.Reference.ToString(), Units.FormatSize(entry.Size), statuses[i] }),
        ];

        int modelWidth = rows.Max(row => row[0].Length);
        int sizeWidth = rows.Max(row => row[1].Length);
        foreach (string[] row in rows)
        {
            output.WriteLine($"{row[0].PadRight(modelWidth)}   {row[1].PadLeft(sizeWidth)}   {row[2]}");
        }

        output.WriteLine();
        output.WriteLine($"Models directory: {store.DirectoryPath}");
    }
}
