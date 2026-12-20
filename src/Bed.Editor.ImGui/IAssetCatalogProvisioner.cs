using Bed.Editor;
namespace Bed.Editor.ImGui;

/// <summary>App-owned startup acquisition; UI never treats a browser path as admitted derived content.</summary>
public interface IAssetCatalogProvisioner
{
    /// <summary>Returns an owned admission for an existing assets folder, or null when no folder exists.</summary>
    ProjectAssetCatalog? Open(ProjectPaths project, string? assetsFolder = null);
}

/// <summary>One startup admission and its diagnostics. Disposing closes catalog selection authority.</summary>
public sealed record ProjectAssetCatalog(AssetBrowser Browser, AssetCatalog Catalog, IDisposable Owner,
    IReadOnlyList<string> Problems) : IDisposable
{
    /// <summary>Nonblocking importer diagnostics, displayed without revoking valid placement admission.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
    /// <summary>Optional app-owned audio preview, disposed with this admission.</summary>
    public IAssetAudioPreview? AudioPreview { get; init; }
    /// <summary>Optional readers for adjacent sprite definitions keyed by admitted asset id.</summary>
    public IReadOnlyDictionary<string, Func<byte[]>> SpriteDefinitions { get; init; } = new Dictionary<string, Func<byte[]>>();
    /// <summary>Checked writers for sprite metadata. Arguments are expected bytes, replacement and image hash.</summary>
    public IReadOnlyDictionary<string,Action<byte[],byte[],string>> SpriteWriters { get; init; } = new Dictionary<string,Action<byte[],byte[],string>>();
    /// <summary>Releases audio resources and the app's acquisition owner.</summary>
    public void Dispose() { try { AudioPreview?.Dispose(); } finally { Owner.Dispose(); } }
}
