using System.IO;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
namespace ExtractorGui;

internal static class BlueprintRelocation {
    internal sealed record Layout(List<(KismetExpression Node,uint Offset)> Nodes,uint End,Dictionary<KismetExpression,uint> Ends);
    internal static Layout Locate(UAsset asset,FunctionExport function){
        var nodes=new List<(KismetExpression,uint)>();uint end=0;
        foreach(var expression in function.ScriptBytecode??[])expression.Visit(asset,ref end,(node,offset)=>nodes.Add((node,offset)));
        return new(nodes,end,nodes.ToDictionary(n=>n.Item1,n=>checked(n.Item2+n.Item1.GetSize(asset))));
    }
    internal static void Apply(UAsset before,UAsset after){
        var maps=new Dictionary<int,Dictionary<uint,uint>>();
        for(int i=0;i<before.Exports.Count;i++){
            if(before.Exports[i] is not FunctionExport oldFunction||after.Exports[i] is not FunctionExport newFunction)continue;
            var old=Locate(before,oldFunction);var updated=Locate(after,newFunction);
            if(old.Nodes.Count!=updated.Nodes.Count)throw new IOException("Blueprint instruction topology changed: "+oldFunction.ObjectName);
            var map=new Dictionary<uint,uint>{{old.End,updated.End}};
            for(int n=0;n<old.Nodes.Count;n++){
                var a=old.Nodes[n].Node;var z=updated.Nodes[n].Node;
                if(a.Token!=z.Token&&!(a is EX_StringConst&&z is EX_UnicodeStringConst))throw new IOException("Blueprint instruction type changed");
                map[old.Nodes[n].Offset]=updated.Nodes[n].Offset;
                // Switch end targets can precede an unvisited terminator, so retain expression ends too.
                var boundary=old.Ends[a];var target=updated.Ends[z];
                if(map.TryGetValue(boundary,out var prior)&&prior!=target)throw new IOException("Ambiguous Blueprint expression boundary");
                map[boundary]=target;
            }
            maps[i+1]=map;
            uint Move(uint value)=>map.TryGetValue(value,out var target)?target:throw new IOException($"Unresolved Blueprint jump {oldFunction.ObjectName} @ {value}");
            for(int n=0;n<old.Nodes.Count;n++){
                var a=old.Nodes[n].Node;var z=updated.Nodes[n].Node;
                switch(a){
                    case EX_Jump x:((EX_Jump)z).CodeOffset=Move(x.CodeOffset);break;
                    case EX_JumpIfNot x:((EX_JumpIfNot)z).CodeOffset=Move(x.CodeOffset);break;
                    case EX_PushExecutionFlow x:((EX_PushExecutionFlow)z).PushingAddress=Move(x.PushingAddress);break;
                    case EX_SkipOffsetConst x:((EX_SkipOffsetConst)z).Value=Move(x.Value);break;
                    case EX_Context x:
                        if(x.Offset!=x.ContextExpression.GetSize(before))throw new IOException("Unexpected Blueprint context span");
                        ((EX_Context)z).Offset=((EX_Context)z).ContextExpression.GetSize(after);break;
                    case EX_SwitchValue x:
                        var y=(EX_SwitchValue)z;y.EndGotoOffset=Move(x.EndGotoOffset);
                        for(int c=0;c<x.Cases.Length;c++){var item=y.Cases[c];item.NextOffset=Move(x.Cases[c].NextOffset);y.Cases[c]=item;}break;
                    case EX_Skip:
                        if(old.End!=updated.End)throw new IOException("Blueprint EX_Skip requires a dedicated relative-span adapter");break;
                }
            }
        }
        // Event stubs pass an integer entry point into an Ubergraph function.
        foreach(var function in after.Exports.OfType<FunctionExport>()){
            foreach(var (node,_) in Locate(after,function).Nodes){
                if(node is EX_FinalFunction call&&call.StackNode.Index>0&&maps.TryGetValue(call.StackNode.Index,out var map)
                    &&after.Exports[call.StackNode.Index-1].ObjectName.ToString().StartsWith("ExecuteUbergraph_",StringComparison.Ordinal)
                    &&call.Parameters.FirstOrDefault() is EX_IntConst entry){
                    if(!map.TryGetValue(checked((uint)entry.Value),out var target))throw new IOException("Unresolved Ubergraph entry point");
                    entry.Value=checked((int)target);
                }
            }
        }
    }
}
