using System.Net;
using System.Net.Http.Headers;

namespace Simply.Core.Tests.Store;

/// <summary>
/// Serves a file from memory as a model repository would, in chunks and honouring <c>Range</c> requests,
/// so that downloads are tested without the network.
/// </summary>
internal sealed class FakeModelServer(byte[] content) : HttpMessageHandler
{
    public const int ChunkSize = 64 * 1024;

    public byte[] Content { get; set; } = content;

    /// <summary>
    /// Gets or sets a value indicating whether the server answers every request with the whole file and <c>200</c>.
    /// </summary>
    public bool IgnoreRange { get; set; }

    /// <summary>
    /// Gets or sets the status of every answer, to simulate an error.
    /// </summary>
    public HttpStatusCode? Status { get; set; }

    /// <summary>
    /// Gets or sets a callback that runs after each chunk is sent, with the bytes sent so far in the answer.
    /// </summary>
    public Action<long>? OnChunkSent { get; set; }

    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        if (Status is { } status)
        {
            return Task.FromResult(new HttpResponseMessage(status) { RequestMessage = request });
        }

        long from = IgnoreRange ? 0 : request.Headers.Range?.Ranges.Single().From ?? 0;
        var response = new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
        {
            RequestMessage = request,
            Content = new StreamContent(new ChunkedStream(Content[(int)from..], this)),
        };
        if (from > 0)
        {
            response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, Content.Length - 1, Content.Length);
        }

        return Task.FromResult(response);
    }

    private sealed class ChunkedStream(byte[] buffer, FakeModelServer server) : MemoryStream(buffer, writable: false)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> destination, CancellationToken cancellationToken = default)
        {
            int read = await base.ReadAsync(destination[..Math.Min(destination.Length, ChunkSize)], cancellationToken);
            if (read > 0)
            {
                server.OnChunkSent?.Invoke(Position);
            }

            return read;
        }
    }
}
