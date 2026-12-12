using System.Diagnostics;
using System.Collections.Concurrent;
using System.Text.Json;
namespace ExtractorGui;
public partial class MainWindow {
    private bool _aiWorker,_closeAfterAi;
    private bool _aiCaptureState;
    private string? _aiFinalState;
    private JsonElement? _aiPendingCredential;
    private readonly ConcurrentQueue<string> _aiMessages=new();
    private void SendAiState(object state){if(_aiCaptureState)_aiFinalState=JsonSerializer.Serialize(state,Json);else Send(state);}
    private async Task AiBackground(string operation,Func<Task> work) {
        if(_aiWorker)throw new InvalidOperationException("Pause the AI task before changing project data.");
        _aiWorker=true;_aiActive=true;
        Send(new{type="aiOperation",busy=true,operation,time=DateTimeOffset.Now.ToString("O"),completed=0,total=0});
        try{await Task.Run(work);}
        finally{
            _aiActive=false;
            _aiCaptureState=true;
            try{await Task.Run(SendAi);}
            finally{
                _aiCaptureState=false;_aiWorker=false;
                while(_aiMessages.TryDequeue(out string? json))SendJson(json);
                if(_aiFinalState is {} state){_aiFinalState=null;SendJson(state);}
                SendAiLibrary();Send(new{type="aiOperation",busy=false,operation});
                if(_aiPendingCredential is {} credential){_aiPendingCredential=null;await HandleAi(credential);}
                if(_closeAfterAi){_closeAfterAi=false;_ = Dispatcher.BeginInvoke((Action)Close);}
            }
        }
    }
    private Task AiBackground(string operation,Action work)=>AiBackground(operation,()=>{work();return Task.CompletedTask;});
    private Action<int,int> AiProgress(string operation) {
        var watch=Stopwatch.StartNew();string time=DateTimeOffset.Now.ToString("O");
        return (completed,total)=>{if(completed!=0&&completed!=total&&watch.ElapsedMilliseconds<200)return;watch.Restart();Send(new{type="aiOperation",busy=true,operation,time,completed,total});};
    }
}
