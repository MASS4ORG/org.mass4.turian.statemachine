namespace Turian.Editor.StateMachine;

/// <summary>The signal and parameter assets of the project, for pickers and node labels.</summary>
/// <param name="database">The project's assets; null offers none.</param>
public sealed class StateMachineAssets(AssetDatabase? database)
{
    readonly Dictionary<Guid, DataAsset> loaded = [];

    /// <summary>The assets of one kind, by file name.</summary>
    public IReadOnlyList<(T Asset, string Name)> All<T>() where T : DataAsset
    {
        var type = TypeRegistry.GetIdOrThrow(typeof(T));
        return database is null
            ? []
            : [.. database.GetAssetsSnapshot()
                .Where(record => record.DataAssetPayloadTypeId == type)
                .Select(record => (Asset: Load(record.AssetId) as T, Name: NameOf(record)))
                .Where(static entry => entry.Asset is not null)
                .OrderBy(static entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .Select(static entry => (entry.Asset!, entry.Name))];
    }

    /// <summary>The asset with this id, or null when the project does not have it.</summary>
    public DataAsset? Load(Guid id)
    {
        if (loaded.TryGetValue(id, out var asset))
        {
            return asset;
        }

        if (database is null || !database.TryGetAsset(id, out var record) || record is null)
        {
            return null;
        }

        var path = Path.Combine(record.ProjectRootPath, record.SourceRelativePath);
        if (File.Exists(path) && DataAsset.LoadContent(path, database) is { } read)
        {
            loaded[id] = asset = read;
        }

        return asset;
    }

    /// <summary>The file name of an asset, or "missing".</summary>
    public string Name(Guid id) =>
        database is not null && database.TryGetAsset(id, out var record) && record is not null
            ? NameOf(record)
            : "missing";

    static string NameOf(AssetRecord record) => Path.GetFileNameWithoutExtension(record.SourceRelativePath);
}
