using Bed.Editor;
using Brutal.ImGuiApi;
using Brutal.Numerics;
using Im = Brutal.ImGuiApi.ImGui;

namespace Bed.Editor.ImGui;

internal sealed partial class SpritePreview
{
    private readonly ProjectAssetCatalog project;
    private readonly AssetEntry[] entries;
    private AssetEntry selected;
    private AssetCatalog.Lease? lease;
    private SpriteSheet? sheet;
    private byte[] pixels = [];
    private string error = "";
    private int index, lastFrame = -1, zoom = 3, rate = 2;
    private static readonly float[] Rates = [.25f,.5f,1,1.5f,2];
    private bool paused, flip, anchor;
    private double time;
    internal bool HasAnimation => sheet != null;

    internal SpritePreview(ProjectAssetCatalog project, bool loadFirst = true)
    {
        this.project = project;
        entries = project.Browser.Entries.Where(e => project.SpriteDefinitions.ContainsKey(e.Guid)).ToArray();
        selected = entries[0];
        if (loadFirst) Load(selected);
    }

    private void Load(AssetEntry entry)
    {
        if (Dirty) { message="Save clips or discard edits before switching or reloading."; return; }
        history.Clear();
        selected = entry;
        sheet = null;
        pixels = [];
        index = 0;
        time = 0;
        paused = false;
        error = "";
        lease = project.Catalog.Resolve(entry.Guid).Current;
        if (lease?.Texture is not {} tex || project.Browser.Index.Resolve(entry.Guid) is null)
        { error = "Reimport the PNG and reopen the project."; return; }
        try
        {
            if (tex.Format != AssetCatalog.TextureEncoding.Rgba8Srgb || lease.Length > Bed.Runtime.BedTextureReader.MaxBytes ||
                (long)tex.Width * tex.Height * 4 != lease.Length)
                throw new InvalidDataException("Expected a prepared RGBA texture.");
            var json = project.SpriteDefinitions[entry.Guid]();
            // A matching stem alone does not make ordinary JSON an animation.
            using var metadata = System.Text.Json.JsonDocument.Parse(json);
            if (metadata.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object ||
                !metadata.RootElement.TryGetProperty("animations"u8, out _)) return;
            var parsed = SpriteSheet.Parse(json,entry.Name,tex.Width,tex.Height);
            pixels = new byte[lease.Length];
            lease.CopyTo(pixels);
            sheet = parsed;
            history.Start(json);
            ResetFields();
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException
            or System.Text.Json.JsonException or UnauthorizedAccessException)
        { error = ex.Message; }
    }

    internal void Draw()
    {
        if (entries.Length>1 && Ui.BeginCombo("Sheet"u8,$"{selected.RelativePath}"))
        {
            foreach (var entry in entries)
                if (Ui.Selectable($"{entry.RelativePath}",entry==selected)) Load(entry);
            Ui.EndCombo();
        }
        else if (entries.Length==1) Ui.TextWrapped($"{selected.Name}");
        DrawSelected(selected);
    }

    internal void DrawSelected(AssetEntry entry)
    {
        if (!project.SpriteDefinitions.ContainsKey(entry.Guid)) return;
        if (entry!=selected || (lease is null && error.Length==0) || !ReferenceEquals(lease,project.Catalog.Resolve(entry.Guid).Current)) Load(entry);
        if (sheet is {} s)
        {
            var now = Im.GetFrameCount();
            var clip = s.Clips[index];
            if (!paused && now == lastFrame+1)
            {
                time += Im.GetIO().DeltaTime * 1000d * Rates[rate];
                if (clip.Loop) time %= clip.Total;
                else if (time>=clip.Total) { time=clip.Total; paused=true; }
            }
            lastFrame=now;
            if (Ui.BeginCombo("Animation"u8,$"{clip.Name}"))
            {
                for (var i=0;i<s.Clips.Length;i++)
                    if (Ui.Selectable($"{s.Clips[i].Name}",i==index))
                    { index=i; clip=s.Clips[i]; time=0; paused=false; ResetFields(); }
                Ui.EndCombo();
            }
            int frame = clip.At(time);
            Canvas(s,clip,frame);
            Ui.TextWrapped($"Frame {frame+1} / {clip.Times.Length}   {clip.Times[frame]} ms   {(clip.Loop ? "Loop" : "Once")}");
            if (Ui.Button(paused ? "Play###motion"u8 : "Pause###motion"u8))
            { if (time>=clip.Total) time=0; paused=!paused; }
            Im.SameLine();
            if (Ui.Button("Replay"u8)) { time=0; paused=false; }
            Im.SameLine();
            if (Ui.Button("Prev"u8)) Step(-1);
            Im.SameLine();
            if (Ui.Button("Next"u8)) Step(1);
            void Step(int direction)
            {
                paused=true;
                var target=(frame+direction+clip.Times.Length)%clip.Times.Length;
                time=clip.Times.Take(target).Sum();
            }
            if (Ui.BeginCombo("Speed"u8,$"{Rates[rate]}x"))
            {
                for (int i=0;i<Rates.Length;i++) if(Ui.Selectable($"{Rates[i]}x",rate==i)) rate=i;
                Ui.EndCombo();
            }
            if (Ui.BeginCombo("Zoom"u8,$"{zoom}x"))
            {
                for (int i=1;i<=8;i++) if(Ui.Selectable($"{i}x",zoom==i)) zoom=i;
                Ui.EndCombo();
            }
            Ui.Checkbox("Flip"u8,ref flip);
            Im.SameLine();
            Ui.Checkbox("Anchor"u8,ref anchor);
        }
        else if (error.Length>0) Ui.TextWrapped($"Animation unavailable. {error}");
        else return;
        if (sheet != null && Im.GetContentRegionAvail().X > 300) Im.SameLine();
        if (Ui.Button("Reload clips"u8)) Load(entry);
    }

    private void Canvas(SpriteSheet s,SpriteClip clip,int frame)
    {
        int w=s.Width,h=s.Height, mid=Math.Max(s.X,w-s.X);
        float2 size=new((mid*2+4)*zoom,(h+4)*zoom);
        var at=Im.GetCursorScreenPos();
        Im.InvisibleButton("##sprite-frame"u8,size);
        Ui.RecordCanvas($"{selected.Name}, {clip.Name}, {w} x {h} pixels, facing {(flip ? s.Facing=="left"?"right":"left" : s.Facing)}");
        if (!Im.IsItemVisible()) return;
        var draw=Im.GetWindowDrawList();
        draw.AddRectFilled(at,at+size,new ImColor8(40,59,71,255));
        var origin=at+new float2((mid+2)*zoom,(s.Y+2)*zoom);
        draw.AddRectFilled(new float2(at.X,origin.Y),new float2(at.X+size.X,origin.Y+1),new ImColor8(91,126,139,255));
        int cell=clip.Cells[frame], columns=lease!.Width!.Value/w;
        for(int y=0;y<h;y++)
        {
            int offset=((cell/columns*h+y)*lease.Width.Value+cell%columns*w)*4;
            for(int x=0;x<w;)
            {
                int start=x;
                var pixel=pixels.AsSpan(offset+x*4,4);
                while(++x<w && pixel.SequenceEqual(pixels.AsSpan(offset+x*4,4))) { }
                if(pixel[3]==0) continue;
                var left=flip?s.X-x:start-s.X;
                var right=flip?s.X-start:x-s.X;
                draw.AddRectFilled(origin+new float2(left*zoom,(y-s.Y)*zoom),
                    origin+new float2(right*zoom,(y+1-s.Y)*zoom),new ImColor8(pixel[0],pixel[1],pixel[2],pixel[3]));
            }
        }
        if (pointsVisible)
            foreach (var point in clip.Points.Values)
            {
                var pos=origin+new float2((point.X-s.X)*zoom*(flip?-1:1),(point.Y-s.Y)*zoom);
                draw.AddRectFilled(pos-new float2(3,3),pos+new float2(3,3),new ImColor8(70,255,210,255));
            }
        if(anchor)
        {
            var gold=new ImColor8(255,211,65,255);
            draw.AddRectFilled(origin-new float2(6,1),origin+new float2(6,1),gold);
            draw.AddRectFilled(origin-new float2(1,6),origin+new float2(1,6),gold);
        }
    }
}
