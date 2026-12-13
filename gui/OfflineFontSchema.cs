using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Text.Json;
using UAssetAPI.Unversioned;

namespace ExtractorGui;

internal static class OfflineFontSchema {
    internal static Usmap Create(){
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Workbench.OfflineFontSchema")??throw new IOException("Offline font layout resource is missing.");
        using var doc=JsonDocument.Parse(stream);
        var result=new Usmap{Schemas=new Dictionary<string,UsmapSchema>(StringComparer.OrdinalIgnoreCase),EnumMap=new Dictionary<string,UsmapEnum>(StringComparer.OrdinalIgnoreCase),NameMap=[]};
        foreach(var item in doc.RootElement.GetProperty("enums").EnumerateObject())result.EnumMap[item.Name]=new UsmapEnum(item.Name,new ConcurrentDictionary<long,string>(item.Value.EnumerateObject().ToDictionary(p=>long.Parse(p.Name,System.Globalization.CultureInfo.InvariantCulture),p=>p.Value.GetString()!)));
        UsmapPropertyData Read(JsonElement node){
            var kind=Enum.Parse<UAssetAPI.Unversioned.EPropertyType>(node.GetProperty("type").GetString()!);
            if(node.TryGetProperty("struct",out var s))return new UsmapStructData(s.GetString()!);
            if(node.TryGetProperty("enum",out var e))return new UsmapEnumData{Name=e.GetString()!,InnerType=Read(node.GetProperty("inner")),Values=result.EnumMap.TryGetValue(e.GetString()!,out var values)?values.Values.OrderBy(x=>x.Key).Select(x=>x.Value).ToList():[]};
            if(node.TryGetProperty("value",out var v))return new UsmapMapData{InnerType=Read(node.GetProperty("inner")),ValueType=Read(v)};
            if(node.TryGetProperty("inner",out var inner))return new UsmapArrayData(kind){InnerType=Read(inner)};
            return new UsmapPropertyData(kind);
        }
        foreach(var item in doc.RootElement.GetProperty("schemas").EnumerateArray()){
            var properties=new ConcurrentDictionary<int,UsmapProperty>();
            foreach(var p in item.GetProperty("properties").EnumerateArray())properties[p.GetProperty("index").GetInt32()]=new UsmapProperty(p.GetProperty("name").GetString()!,checked((ushort)p.GetProperty("schemaIndex").GetInt32()),checked((ushort)p.GetProperty("arrayIndex").GetInt32()),checked((byte)p.GetProperty("arraySize").GetInt32()),Read(p.GetProperty("data")));
            var name=item.GetProperty("name").GetString()!;
            result.Schemas[name]=new UsmapSchema(name,item.GetProperty("parent").GetString(),checked((ushort)item.GetProperty("count").GetInt32()),properties,true,item.GetProperty("parentModule").GetString()){ModulePath=item.GetProperty("module").GetString()};
        }
        return result;
    }
}
