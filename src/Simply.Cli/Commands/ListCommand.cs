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
        var list = new Command(
            "list",
            "List the models of the catalog with their size and whether they are downloaded, judged by the size of their file. " +
            "'simply pull' verifies their SHA-256.");
        list.SetAction(_ => Run(Console.Out, Console.Error));
        return list;
    }

    /// <summary>
    /// Writes the catalog and the state of each model in the models directory.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="store">The models directory.</param>
    /// <param name="output">Where the table is written.</param>
    internal static void Write(ModelCatalog catalog, ModelStore store, TextWriter output)
    {
        string[][] rows =
        [
            ["MODEL", "SIZE", "STATUS"],
            .. catalog.Models.Select(entry => new[]
            {
                entry.Reference.ToString(),
                Units.FormatSize(entry.Size),
                store.GetState(entry).ToString().ToLowerInvariant(),
            }),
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

    private static int Run(TextWriter output, TextWriter error)
    {
        ModelStore store;
        try
        {
            store = ModelStore.Locate();
        }
        catch (ModelStoreException exception)
        {
            error.WriteLine(exception.Message);
            return 1;
        }

        Write(ModelCatalog.Default, store, output);
        return 0;
    }
}
