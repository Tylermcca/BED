using System.Text.Json;

namespace Bed.Editor.ImGui;

// Clip coordinates are in source pixels. Never calculate UVs from the scaled thumbnail.
internal sealed record SpriteSheet(int Width, int Height, int X, int Y, string Facing, SpriteClip[] Clips)
{
    internal static SpriteSheet Parse(byte[] json, string image, int width, int height)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 10 });
        var root = doc.RootElement;
        static JsonElement Get(JsonElement obj, string name, JsonValueKind kind)
            => obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var value) && value.ValueKind == kind
                ? value : throw new InvalidDataException($"Check the {name} field.");
        static int Number(JsonElement v, string field, int min, int max)
            => v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) && n >= min && n <= max
                ? n : throw new InvalidDataException($"Set {field} between {min} and {max}.");
        if (!image.Equals(Get(root,"image",JsonValueKind.String).GetString(),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Set image to {image} without a folder.");
        int w = Number(Get(root,"frameWidth",JsonValueKind.Number),"frameWidth",1,96);
        int h = Number(Get(root,"frameHeight",JsonValueKind.Number),"frameHeight",1,96);
        if (width % w != 0 || height % h != 0) throw new InvalidDataException("Use a grid of complete frames.");
        var anchor = Get(root,"anchor",JsonValueKind.Array);
        if (anchor.GetArrayLength()!=2) throw new InvalidDataException("Use [x, y] for anchor.");
        var facing = Get(root,"facing",JsonValueKind.String).GetString();
        if (facing is not ("left" or "right")) throw new InvalidDataException("Set facing to left or right.");
        var clips = new List<SpriteClip>();
        foreach (var item in Get(root,"animations",JsonValueKind.Object).EnumerateObject())
        {
            if (clips.Count>=64 || string.IsNullOrWhiteSpace(item.Name) || item.Name.Length>40 ||
                item.Name.Any(c => char.IsControl(c) || c=='#') || clips.Any(c => c.Name==item.Name))
                throw new InvalidDataException("Use up to 64 unique short clip names without #.");
            var row = Number(Get(item.Value,"row",JsonValueKind.Number),"row",0,height/h-1);
            var times = Get(item.Value,"durationMs",JsonValueKind.Array);
            if (times.GetArrayLength()<1 || times.GetArrayLength()>(item.Value.TryGetProperty("cells"u8,out _)?1024:Math.Min(width/w,1024)))
                throw new InvalidDataException("Supply one durationMs entry per frame in the row, up to 1024.");
            if (!item.Value.TryGetProperty("loop"u8,out var loop) || loop.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException("Set loop to true or false.");
            var cells = Enumerable.Range(row*(width/w),times.GetArrayLength()).ToArray();
            if (item.Value.TryGetProperty("cells"u8,out var ids))
            {
                if (ids.ValueKind!=JsonValueKind.Array || ids.GetArrayLength()!=cells.Length)
                    throw new InvalidDataException("Give each duration one source cell.");
                cells = ids.EnumerateArray().Select(v=>Number(v,"cell",0,(width/w)*(height/h)-1)).ToArray();
            }
            var points = new Dictionary<string,(int X,int Y)>();
            if (item.Value.TryGetProperty("attachments"u8,out var props))
            {
                if (props.ValueKind!=JsonValueKind.Object) throw new InvalidDataException("Use named attachments.");
                foreach (var point in props.EnumerateObject())
                {
                    if (point.Value.ValueKind!=JsonValueKind.Array || point.Value.GetArrayLength()!=2 ||
                        string.IsNullOrWhiteSpace(point.Name) || point.Name.Length>40 || point.Name.Contains('#') ||
                        point.Name.Any(char.IsControl) || points.ContainsKey(point.Name))
                        throw new InvalidDataException("Use unique attachment names and [x,y] coordinates.");
                    points.Add(point.Name,(Number(point.Value[0],"point x",0,w),Number(point.Value[1],"point y",0,h)));
                }
            }
            clips.Add(new(item.Name,row,times.EnumerateArray().Select(t=>Number(t,"durationMs",1,60000)).ToArray(),loop.GetBoolean(),cells,points));
        }
        if (clips.Count==0) throw new InvalidDataException("Add at least one clip to animations.");
        return new(w,h,Number(anchor[0],"anchor x",0,w),Number(anchor[1],"anchor y",0,h),facing,clips.ToArray());
    }
}

internal sealed record SpriteClip(string Name, int Row, int[] Times, bool Loop, int[] Cells, Dictionary<string,(int X,int Y)> Points)
{
    internal int Total { get; } = Times.Sum();
    internal int At(double elapsed)
    {
        if (Loop) elapsed %= Total;
        for (int i=0; i<Times.Length-1; i++)
        {
            if (elapsed<Times[i]) return i;
            elapsed-=Times[i];
        }
        return Times.Length-1;
    }
}
