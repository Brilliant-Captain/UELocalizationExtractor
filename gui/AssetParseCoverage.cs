using UAssetAPI;
using UAssetAPI.ExportTypes;

namespace ExtractorGui;

// Loading a package header successfully does not mean its properties or bytecode were parsed.
internal static class AssetParseCoverage {
    internal sealed record Issue(string Asset,string Code,string Reason,int RawExports,int TotalExports,string[] ExportSamples);
    internal static Issue? Inspect(UAsset asset,string relative){
        var raw=asset.Exports.OfType<RawExport>().ToArray();
        if(raw.Length==0)return null;
        bool unversioned=asset.HasUnversionedProperties;
        return new(relative,unversioned?"unversioned_properties":"raw_exports",
            unversioned?"Unversioned properties need matching schema mappings; raw exports were not parsed."
                :"Some exports remain raw data; check the engine version and serialization support.",
            raw.Length,asset.Exports.Count,raw.Take(8).Select(e=>e.ObjectName.ToString()).ToArray());
    }
}
