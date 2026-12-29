using System.Net;
using Platform.Live.Application.HoleMap;
using Platform.Testing;

namespace Platform.Live.Tests.HoleMap;

internal sealed class PretendPhone(HttpClient client)
{
    private readonly Dictionary<string, MapCellCopy> _cells = [];
    private string? _tag;

    public int CellsLoaded { get; private set; }

    public Guid[] Dangers => [.. _cells.Values.SelectMany(cell => cell.Dangers).Select(danger => danger.Id).Order()];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async Task<bool> SyncAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/hole-map");

        if (_tag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", _tag);
        }

        using var answer = await client.SendAsync(request, Token);

        if (answer.StatusCode == HttpStatusCode.NotModified)
        {
            return false;
        }

        var index = await answer.ReadAsync<HoleMapIndex>();
        var wanted = index.Cells
            .Where(cell => _cells.GetValueOrDefault(cell.Key)?.Version != cell.Version)
            .Select(cell => cell.Key)
            .ToArray();

        foreach (var gone in _cells.Keys.Except(index.Cells.Select(cell => cell.Key)).ToArray())
        {
            _cells.Remove(gone);
        }

        if (wanted.Length > 0)
        {
            var cells = await (await client.GetAsync($"/hole-map/cells?keys={string.Join(',', wanted)}", Token))
                .ReadAsync<MapCellCopy[]>();

            foreach (var cell in cells)
            {
                _cells[cell.Key] = cell;
                CellsLoaded++;
            }
        }

        _tag = answer.Headers.ETag!.ToString();
        return true;
    }
}
