using System.Text.Json;
using System.Text.Json.Nodes;
using Brutal.ImGuiApi;
using Brutal.Numerics;
using Im = Brutal.ImGuiApi.ImGui;

namespace Bed.Editor.ImGui;

internal sealed class ClipHistory
{
    internal sealed record State(byte[] Data,int Clip,int Frame);
    private readonly List<State> states=[];
    private int cursor;
    internal byte[] Saved {get;private set;}=[];
    internal long Revision {get;private set;}
    internal bool Dirty=>states.Count>0 && !Current.Data.AsSpan().SequenceEqual(Saved);
    internal State Current=>states[cursor];
    internal bool CanMove(int offset)=>cursor+offset>=0 && cursor+offset<states.Count;
    internal void Clear(){states.Clear(); cursor=0; Revision++;}
    internal void Start(byte[] data){Clear(); states.Add(new(data,0,0)); Saved=data;}
    internal void MarkSaved()=>Saved=Current.Data;
    internal void Move(int delta){cursor+=delta;Revision++;}
    internal void Push(State next,int oldClip,int oldFrame)
    {
        states[cursor]=new(Current.Data,oldClip,oldFrame);
        states.RemoveRange(cursor+1,states.Count-cursor-1);
        states.Add(next);
        if(states.Count>101)states.RemoveAt(0);
        cursor=states.Count-1;
        Revision++;
    }
}

internal sealed partial class SpritePreview
{
    private readonly ClipHistory history=new();
    internal bool Dirty=>history.Dirty;
    internal long Revision=>history.Revision;
    private string message="";
    internal string Message=>message;
    private ImInputString clipName=new(192,""u8), pointName=new(192,"hand"u8);
    private int slot, sourceCell, duration, firstRow, firstColumn, firstSlot;
    private bool pointsVisible=true, confirmDiscard;
    private static readonly JsonSerializerOptions Format=new(){WriteIndented=true};

    private void ResetFields()
    {
        if(sheet is not {} s)return;
        var c=s.Clips[index];
        clipName=new(192,c.Name);
        slot=firstSlot=firstColumn=0;
        sourceCell=c.Cells[0]; duration=c.Times[0];
        firstRow=Math.Min(sourceCell/(lease!.Width!.Value/s.Width),Math.Max(0,lease.Height!.Value/s.Height-4));
        message="";confirmDiscard=false;
    }

    private void SelectSlot(int position)
    {
        var c=sheet!.Clips[index];
        slot=position; sourceCell=c.Cells[slot]; duration=c.Times[slot];
        time=c.Times.Take(slot).Sum(); paused=true;
        if(slot<firstSlot || slot>=firstSlot+8)firstSlot=slot/8*8;
    }

    private SpriteSheet Parse(byte[] data)=>SpriteSheet.Parse(data,selected.Name,lease!.Width!.Value,lease.Height!.Value);
    private void Change(Action<JsonObject,JsonObject,JsonObject> action,int? nextSlot=null,int? nextClip=null)
    {
        try
        {
            var root=JsonNode.Parse(history.Current.Data)!.AsObject();
            var clips=root["animations"]!.AsObject();
            action(root,clips,clips[sheet!.Clips[index].Name]!.AsObject());
            var data=JsonSerializer.SerializeToUtf8Bytes(root,Format);
            if(data.Length>65536)throw new InvalidDataException("Keep the clip file under 64 KiB.");
            var parsed=Parse(data);
            var target=nextClip??index;
            var frame=nextSlot??slot;
            history.Push(new(data,target,frame),index,slot);
            sheet=parsed;
            if(target!=index || clipName.ToString()!=parsed.Clips[target].Name)
            { index=target; ResetFields(); }
            SelectSlot(frame);
            message=""; confirmDiscard=false;
        }
        catch(Exception e) when(e is InvalidDataException or ArgumentException or JsonException or InvalidOperationException)
        { message=e.Message; }
    }

    private void Restore(int offset)
    {
        if(!history.CanMove(offset))return;
        history.Move(offset);
        var state=history.Current;
        sheet=Parse(state.Data);index=state.Clip;
        ResetFields();SelectSlot(state.Frame);
    }

    internal bool SaveClips()
    {
        if(!Dirty)return true;
        try
        {
            if(!project.SpriteWriters.TryGetValue(selected.Guid,out var write) ||
               !ReferenceEquals(lease,project.Catalog.Resolve(selected.Guid).Current))
                throw new IOException("Reopen the project to check this asset.");
            write(history.Saved,history.Current.Data,lease!.SourceHash);
            history.MarkSaved(); confirmDiscard=false;message="Clips saved.";return true;
        }
        catch(Exception e) when(e is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException or ArgumentException)
        {message=e.Message;return false;}
    }

    private void Sequence(List<int> cells,List<int> times,int target)
    {
        Change((_,_,c)=>{
            c["cells"]=JsonSerializer.SerializeToNode(cells);
            c["durationMs"]=JsonSerializer.SerializeToNode(times);
            c["row"]=cells[0]/(lease!.Width!.Value/sheet!.Width);
        },target);
    }

    private void ClipAction(bool duplicate,bool rename)
    {
        var name=clipName.ToString()?.Trim()??"";
        var s=sheet!;
        if(!rename && name==s.Clips[index].Name)
        {
            string stem=duplicate?name+" copy":"clip";
            name=stem;
            for(int i=2;s.Clips.Any(c=>c.Name==name);i++)name=stem+" "+i;
        }
        if(name.Length==0 || s.Clips.Any(c=>c.Name==name))
        {message="Type a new, unique clip name first.";return;}
        Change((_,clips,c)=>{
            JsonNode next=duplicate||rename?c.DeepClone():new JsonObject{
                ["row"]=sourceCell/(lease!.Width!.Value/s.Width), ["cells"]=new JsonArray(sourceCell),
                ["durationMs"]=new JsonArray(100), ["loop"]=true};
            if(rename)clips.Remove(s.Clips[index].Name);
            clips.Add(name,next);
        },rename?slot:0,s.Clips.Length-(rename?1:0));
    }

    internal void Edit()
    {
        if(sheet is not {} s){Ui.TextWrapped("Reload a valid sheet in Sprite animation."u8);return;}
        var c=s.Clips[index];
        if(Ui.Button("Save clips"u8))SaveClips();
        Im.SameLine();
        Ui.BeginDisabled(!history.CanMove(-1),"No earlier edit");
        var undo=Ui.Button("Undo edit"u8);Ui.EndDisabled();
        if(undo){Restore(-1);return;}
        Im.SameLine();Ui.BeginDisabled(!history.CanMove(1),"No later edit");
        var redo=Ui.Button("Redo edit"u8);Ui.EndDisabled();
        if(redo){Restore(1);return;}
        Im.SameLine();
        if(Dirty)
        {
            if(Ui.Button(confirmDiscard?"Confirm discard"u8:"Discard edits"u8))
            {
                if(confirmDiscard){history.Start(history.Saved);sheet=Parse(history.Saved);index=0;ResetFields();time=0;return;}
                confirmDiscard=true;
            }
            Im.SameLine();Ui.TextWrapped("Unsaved clips"u8);
        }
        else Ui.TextWrapped($"{selected.Name}   /   {s.Width} x {s.Height} px");
        if(message.Length>0){Im.SameLine();Ui.TextWrapped($"{message}");}
        Im.SetNextItemWidth(160);
        if(Ui.BeginCombo("Clip"u8,$"{c.Name}"))
        {
            for(int i=0;i<s.Clips.Length;i++)
                if(Ui.Selectable($"{s.Clips[i].Name}##clip{i}",i==index))
                {index=i;ResetFields();time=0;paused=false;}
            Ui.EndCombo();
            if(c!=s.Clips[index])return;
        }
        Im.SameLine();Im.SetNextItemWidth(142);
        Ui.InputText("Name"u8,clipName);
        Im.SameLine();if(Ui.Button("Rename"u8)){ClipAction(false,true);return;}
        Im.SameLine();if(Ui.Button("Duplicate"u8)){ClipAction(true,false);return;}
        Im.SameLine();if(Ui.Button("New clip"u8)){ClipAction(false,false);return;}
        Im.Separator();
        int cols=lease!.Width!.Value/s.Width,rows=lease.Height!.Value/s.Height;
        Ui.TextWrapped($"Sheet   /   Cell {sourceCell+1}     Select a pose, then replace or insert.");
        if(rows>4 || cols>8)
        {
            Im.SetNextItemWidth(100); Ui.InputInt("First row (0-based)"u8,ref firstRow);
            Im.SameLine();Im.SetNextItemWidth(100);Ui.InputInt("First column"u8,ref firstColumn);
            firstRow=Math.Clamp(firstRow,0,Math.Max(0,rows-4));firstColumn=Math.Clamp(firstColumn,0,Math.Max(0,cols-8));
        }
        var cellSize=Math.Clamp((int)(Im.GetContentRegionAvail().X/8)-9,27,48);
        for(int y=firstRow;y<Math.Min(rows,firstRow+4);y++)
            for(int x=firstColumn;x<Math.Min(cols,firstColumn+8);x++)
            {
                if(x>firstColumn)Im.SameLine();
                int id=y*cols+x;
                if(Tile(s,id,id==sourceCell,cellSize,false,id))sourceCell=id;
            }
        Im.Separator();
        Ui.TextWrapped($"Timeline   /   {c.Name}     {c.Total} ms     Frame {slot+1} of {c.Cells.Length}");
        if(c.Cells.Length>8)
        {
            if(Ui.Button("Back 8"u8))firstSlot=Math.Max(0,firstSlot-8);
            Im.SameLine();if(Ui.Button("Forward 8"u8) && firstSlot+8<c.Cells.Length)firstSlot+=8;
        }
        for(int j=firstSlot;j<Math.Min(firstSlot+8,c.Cells.Length);j++)
        {
            if(j>firstSlot)Im.SameLine();
            if(Tile(s,c.Cells[j],slot==j,cellSize,true,j))SelectSlot(j);
            if(c.At(time)==j)
            {
                var cursor=Im.GetItemRectMin();
                Im.GetWindowDrawList().AddRectFilled(cursor,cursor+new float2(cellSize,3),new ImColor8(72,242,190,255));
            }
        }
        for(int j=firstSlot;j<Math.Min(firstSlot+8,c.Cells.Length);j++)
        {
            if(j>firstSlot)Im.SameLine();
            if(Ui.Button($"{c.Times[j]}##delay{j}",new float2(cellSize,24)))SelectSlot(j);
        }
        var cells=c.Cells.ToList();var times=c.Times.ToList();
        Im.SetNextItemWidth(108);Ui.InputInt("ms"u8,ref duration,10,100);
        Im.SameLine();
        if(Ui.Button("Set time"u8)){times[slot]=duration;Sequence(cells,times,slot);return;}
        Im.SameLine();var loop=c.Loop;
        if(Ui.Checkbox("Loop clip"u8,ref loop)){Change((_,_,obj)=>obj["loop"]=loop);return;}
        Im.SameLine();if(Ui.Button("Replace"u8)){cells[slot]=sourceCell;Sequence(cells,times,slot);return;}
        Im.SameLine();if(Ui.Button("Insert after"u8))
        {cells.Insert(slot+1,sourceCell);times.Insert(slot+1,times[slot]);Sequence(cells,times,slot+1);return;}
        Im.SameLine();if(Ui.Button("Remove"u8))
        {
            if(cells.Count==1){message="Keep one frame in the clip.";return;}
            cells.RemoveAt(slot);times.RemoveAt(slot);Sequence(cells,times,Math.Min(slot,cells.Count-1));return;
        }
        if(Ui.Button("Move earlier"u8)){Move(-1);return;}
        Im.SameLine();if(Ui.Button("Move later"u8)){Move(1);return;}
        Im.SameLine();if(Ui.Button("Select playback frame"u8))SelectSlot(c.At(time));
        void Move(int delta)
        {
            int target=slot+delta;
            if(target<0||target>=cells.Count)return;
            (cells[slot],cells[target])=(cells[target],cells[slot]);
            (times[slot],times[target])=(times[target],times[slot]);
            Sequence(cells,times,target);
        }
        Im.Separator();
        Points(s,c);
    }

    private void Points(SpriteSheet s,SpriteClip c)
    {
        int x=s.X,y=s.Y;
        Im.SetNextItemWidth(100);bool shift=Ui.InputInt("Pivot X"u8,ref x);
        Im.SameLine();Im.SetNextItemWidth(100);shift|=Ui.InputInt("Pivot Y"u8,ref y);
        Im.SameLine();Ui.Checkbox("Show points"u8,ref pointsVisible);
        if(shift){anchor=true;Change((root,_,_)=>root["anchor"]=new JsonArray(x,y));return;}
        Im.SetNextItemWidth(120);Ui.InputText("Attachment"u8,pointName);
        Im.SameLine();
        if(Ui.Button("Add point"u8))
        {
            var name=pointName.ToString()?.Trim()??"";
            if(c.Points.ContainsKey(name)){message="Choose a different point name.";return;}
            Change((_,_,obj)=>{
                obj["attachments"]??=new JsonObject();
                obj["attachments"]![name]=new JsonArray(s.Width/2,s.Height/2);
            });return;
        }
        foreach(var (name,pos) in c.Points)
        {
            int px=pos.X,py=pos.Y;
            Im.SetNextItemWidth(100);bool changed=Ui.InputInt($"X##point-{name}",ref px);
            Im.SameLine();Im.SetNextItemWidth(100);changed|=Ui.InputInt($"Y##point-{name}",ref py);
            Im.SameLine();if(Ui.Button($"Remove {name}##point")){Change((_,_,obj)=>obj["attachments"]!.AsObject().Remove(name));return;}
            if(changed){Change((_,_,obj)=>obj["attachments"]![name]=new JsonArray(px,py));return;}
        }
    }

    private bool Tile(SpriteSheet s,int id,bool chosen,int size,bool timeline,int slotIndex)
    {
        int stride=lease!.Width!.Value,cols=stride/s.Width;
        var pos=Im.GetCursorScreenPos();
        var end=pos+new float2(size,size);
        string label=timeline?$"Timeline frame {slotIndex+1}":$"Source cell {id+1}";
        bool hit=Ui.InvisibleButton($"##sprite-{timeline}-{slotIndex}",label,new float2(size,size));
        if(!Im.IsItemVisible())return hit;
        var draw=Im.GetWindowDrawList();
        var border=chosen?new ImColor8(255,187,55,255):Im.IsItemHovered()?new ImColor8(65,205,190,255):new ImColor8(64,90,103,255);
        draw.AddRectFilled(pos,end,border);
        draw.AddRectFilled(pos+new float2(2,2),end-new float2(2,2),new ImColor8(38,55,68,255));
        int side=size-4,dim=Math.Max(s.Width,s.Height);
        int sourceX=id%cols*s.Width;
        int sourceY=id/cols*s.Height;
        for(int y=0;y<side;y++)
        {
            int sy=y*dim/side-(dim-s.Height)/2;
            if(sy<0 || sy>=s.Height)continue;
            for(int x=0;x<side;x++)
            {
                int sx=x*dim/side-(dim-s.Width)/2;
                if(sx<0 || sx>=s.Width)continue;
                int b=4*((sourceY+sy)*stride+sourceX+sx);
                if(pixels[b+3]==0)continue;
                var at=pos+new float2(x+2,y+2);
                int run=1;
                while(x+run<side)
                {
                    int next=(x+run)*dim/side-(dim-s.Width)/2;
                    if(next>=s.Width || !pixels.AsSpan(b,4).SequenceEqual(pixels.AsSpan(b+4*(next-sx),4)))break;
                    run++;
                }
                draw.AddRectFilled(at,at+new float2(run,1),new ImColor8(pixels[b],pixels[b+1],pixels[b+2],pixels[b+3]));
                x+=run-1;
            }
        }
        return hit;
    }
}
