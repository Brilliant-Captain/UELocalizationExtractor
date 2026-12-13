using System.IO;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
using UAssetAPI.UnrealTypes;
namespace ExtractorGui;

internal static class BlueprintDisplayMap {
    // Only repeat side-effect-free reads, including fields of already-evaluated row structures. Calls remain excluded.
    private static bool Pure(KismetExpression node)=>node is EX_LocalVariable or EX_InstanceVariable or EX_DefaultVariable or EX_StringConst or EX_UnicodeStringConst
        ||node is EX_Context c&&Pure(c.ObjectExpression)&&Pure(c.ContextExpression)
        ||node is EX_StructMemberContext member&&Pure(member.StructExpression);
    internal static List<EX_FinalFunction> Sites(UAsset asset)=>asset.Exports.OfType<FunctionExport>()
        .SelectMany(f=>BlueprintRelocation.Locate(asset,f).Nodes).Select(n=>n.Node).OfType<EX_FinalFunction>()
        .Where(n=>n.StackNode.Index<0&&asset.Imports[-n.StackNode.Index-1].ObjectName.ToString()=="Conv_StringToText"&&n.Parameters.Length==1&&Pure(n.Parameters[0])).ToList();
    private static KismetExpression Clone(KismetExpression node)=>node switch {
        EX_LocalVariable n=>new EX_LocalVariable{Variable=n.Variable},
        EX_InstanceVariable n=>new EX_InstanceVariable{Variable=n.Variable},
        EX_DefaultVariable n=>new EX_DefaultVariable{Variable=n.Variable},
        EX_StructMemberContext n=>new EX_StructMemberContext{StructMemberExpression=n.StructMemberExpression,StructExpression=Clone(n.StructExpression)},
        EX_UnicodeStringConst n=>new EX_UnicodeStringConst{Value=n.Value},
        EX_StringConst n=>new EX_StringConst{Value=n.Value},
        EX_Context n=>new EX_Context{ObjectExpression=Clone(n.ObjectExpression),Offset=n.Offset,PropertyType=n.PropertyType,RValuePointer=n.RValuePointer,ContextExpression=Clone(n.ContextExpression)},
        _=>throw new IOException("Display mapping requires a pure string read")
    };
    private static FPackageIndex Import(UAsset asset,string name,string kind,FPackageIndex outer){
        int found=asset.Imports.FindIndex(i=>i.ObjectName.ToString()==name&&i.ClassName.ToString()==kind&&i.OuterIndex.Index==outer.Index);
        if(found>=0)return new FPackageIndex(-found-1);
        asset.Imports.Add(new Import("/Script/CoreUObject",kind,outer,name,false,asset));return new FPackageIndex(-asset.Imports.Count);
    }
    internal static int Apply(UAsset asset,IReadOnlyList<(string Source,string Translation)> mappings){
        var sites=Sites(asset);if(sites.Count==0)return 0;
        var engine=Import(asset,"/Script/Engine","Package",new FPackageIndex(0));
        var math=Import(asset,"KismetMathLibrary","Class",engine);var strings=Import(asset,"KismetStringLibrary","Class",engine);
        var select=Import(asset,"SelectString","Function",math);var equal=Import(asset,"EqualEqual_StrStr","Function",strings);var either=Import(asset,"BooleanOR","Function",math);
        // Capture virtual layouts before inserting expressions. The relocator accepts retained-node maps.
        var layouts=asset.Exports.OfType<FunctionExport>().ToDictionary(f=>f, f=>BlueprintRelocation.Locate(asset,f));
        var replacements=new Dictionary<KismetExpression,KismetExpression>();
        long totalBytes=0;
        foreach(var site in sites){
            const uint siteBudget=1024*1024;const long assetBudget=4L*1024*1024;
            var original=site.Parameters[0];long lowerBound=mappings.Sum(m=>2L*(m.Source.Length+m.Translation.Length+2)+original.GetSize(asset)+24);
            if(lowerBound>siteBudget)throw new IOException("Display mapping code exceeds the per-site budget; split the labels by widget scope");
            KismetExpression Compare(int i)=>new EX_CallMath{StackNode=equal,Parameters=[Clone(original),new EX_UnicodeStringConst{Value=mappings[i].Source}]};
            KismetExpression Any(int start,int end){
                if(end-start==1)return Compare(start);int mid=start+(end-start)/2;
                return new EX_CallMath{StackNode=either,Parameters=[Any(start,mid),Any(mid,end)]};
            }
            KismetExpression Select(int start,int end){
                if(end-start==1)return new EX_CallMath{StackNode=select,Parameters=[new EX_UnicodeStringConst{Value=mappings[start].Translation},start==mappings.Count-1?original:Clone(original),Compare(start)]};
                int mid=start+(end-start)/2;return new EX_CallMath{StackNode=select,Parameters=[Select(start,mid),Select(mid,end),Any(start,mid)]};
            }
            if(mappings.Count==0)continue;
            var result=Select(0,mappings.Count);uint bytes=result.GetSize(asset);totalBytes+=bytes;
            if(bytes>siteBudget||totalBytes>assetBudget)throw new IOException($"Display mapping code budget exceeded ({bytes} bytes at site, {totalBytes} in asset); split the labels by widget scope");
            VerifyExpression(result,mappings,select.Index,equal.Index,either.Index,original);
            site.Parameters[0]=result;replacements[original]=result;
        }
        RelocateRetained(asset,layouts,replacements);
        return sites.Count;
    }
    private static void VerifyExpression(KismetExpression expression,IReadOnlyList<(string Source,string Translation)> mappings,int select,int equal,int either,KismetExpression original){
        object Evaluate(KismetExpression node,string input)=>node switch {
            EX_UnicodeStringConst c=>c.Value,EX_StringConst c=>c.Value,
            EX_FinalFunction c when c.StackNode.Index==select=>(bool)Evaluate(c.Parameters[2],input)?Evaluate(c.Parameters[0],input):Evaluate(c.Parameters[1],input),
            EX_FinalFunction c when c.StackNode.Index==equal=>string.Equals((string)Evaluate(c.Parameters[0],input),(string)Evaluate(c.Parameters[1],input),StringComparison.Ordinal),
            EX_FinalFunction c when c.StackNode.Index==either=>(bool)Evaluate(c.Parameters[0],input)||(bool)Evaluate(c.Parameters[1],input),
            _ when Pure(node)=>input,_=>throw new IOException("Unexpected display-map expression")
        };
        string unmatched="__unmatched_"+Guid.NewGuid().ToString("N");
        foreach(var input in mappings.Select(m=>m.Source).Append(unmatched)){
            string actualInput=original is EX_UnicodeStringConst u?u.Value:original is EX_StringConst a?a.Value:input;
            string expected=mappings.FirstOrDefault(m=>m.Source==actualInput).Translation??actualInput;
            if((string)Evaluate(expression,input)!=expected)throw new IOException("Display mapping expression verification failed");
        }
    }
    private static void RelocateRetained(UAsset asset,Dictionary<FunctionExport,BlueprintRelocation.Layout> oldLayouts,Dictionary<KismetExpression,KismetExpression> replacements){
        var maps=new Dictionary<int,Dictionary<uint,uint>>();
        foreach(var (function,old) in oldLayouts){
            var now=BlueprintRelocation.Locate(asset,function);var positions=now.Nodes.ToDictionary(n=>n.Node,n=>n.Offset);
            var map=new Dictionary<uint,uint>{{old.End,now.End}};
            foreach(var (node,offset) in old.Nodes){
                var retained=replacements.GetValueOrDefault(node,node);map[offset]=positions[retained];
                var boundary=old.Ends[node];var target=now.Ends[retained];
                if(map.TryGetValue(boundary,out var prior)&&prior!=target)throw new IOException("Ambiguous display-map expression boundary");
                map[boundary]=target;
            }
            maps[asset.Exports.IndexOf(function)+1]=map;
            uint Move(uint value)=>map.TryGetValue(value,out var target)?target:throw new IOException("Unresolved display-map jump: "+value);
            foreach(var (node,_) in old.Nodes){
                switch(node){
                    case EX_Jump n:n.CodeOffset=Move(n.CodeOffset);break;
                    case EX_JumpIfNot n:n.CodeOffset=Move(n.CodeOffset);break;
                    case EX_PushExecutionFlow n:n.PushingAddress=Move(n.PushingAddress);break;
                    case EX_SkipOffsetConst n:n.Value=Move(n.Value);break;
                    case EX_Context n:n.Offset=n.ContextExpression.GetSize(asset);break;
                    case EX_SwitchValue n:n.EndGotoOffset=Move(n.EndGotoOffset);for(int c=0;c<n.Cases.Length;c++){var item=n.Cases[c];item.NextOffset=Move(item.NextOffset);n.Cases[c]=item;}break;
                    case EX_Skip:if(old.End!=now.End)throw new IOException("Display-map EX_Skip needs a dedicated relative-span adapter");break;
                }
            }
        }
        foreach(var function in asset.Exports.OfType<FunctionExport>())foreach(var (node,_) in BlueprintRelocation.Locate(asset,function).Nodes){
            if(node is EX_FinalFunction call&&call.StackNode.Index>0&&maps.TryGetValue(call.StackNode.Index,out var map)
                &&asset.Exports[call.StackNode.Index-1].ObjectName.ToString().StartsWith("ExecuteUbergraph_",StringComparison.Ordinal)
                &&call.Parameters.FirstOrDefault() is EX_IntConst entry){
                if(!map.TryGetValue(checked((uint)entry.Value),out var target))throw new IOException("Unresolved mapped Ubergraph entry");entry.Value=checked((int)target);
            }
        }
    }
}
