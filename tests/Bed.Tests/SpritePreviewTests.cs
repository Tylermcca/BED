using System.Text;
using Bed.Editor.ImGui;
using Xunit;

namespace Bed.Tests;

public sealed class SpritePreviewTests
{
    private const string Sample = """
        {"image":"sample.png","frameWidth":16,"frameHeight":20,"anchor":[7,18],"facing":"right",
         "animations":{"blink":{"row":1,"durationMs":[20,40,70],"loop":true},
                       "land":{"row":0,"durationMs":[80,50],"loop":false}}}
        """;
    private static SpriteSheet Parse(string input) => SpriteSheet.Parse(Encoding.UTF8.GetBytes(input),"sample.png",48,40);
    [Fact]
    public void UnequalFramesAndHold()
    {
        var s=Parse(Sample);
        Assert.Equal((16,20,7,18),(s.Width,s.Height,s.X,s.Y));
        Assert.Equal(1,s.Clips[0].Row);
        Assert.Equal(new[]{0,1,1,2,2,0,1},new double[]{19,20,59,60,129,130,130020}.Select(s.Clips[0].At));
        Assert.Equal(1,s.Clips[1].At(2000));
    }
    [Theory]
    [InlineData("sample.png","../sample.png")]
    [InlineData("16","0")]
    [InlineData("16","17")]
    [InlineData("7,18","7,21")]
    [InlineData("20,40,70","20,0,70")]
    [InlineData("20,40,70","20,40,70,10")]
    [InlineData("20,40,70","")]
    [InlineData("true","1")]
    [InlineData("land","blink")]
    public void RejectInvalidSheets(string oldText, string newText) =>
        Assert.Throws<InvalidDataException>(()=>Parse(Sample.Replace(oldText,newText)));

    [Fact]
    public void ReorderedAcrossRowsAndNamedAttachments()
    {
        var clip=Parse(Sample.Replace("\"blink\":{","\"blink\":{\"cells\":[4,0,4],\"attachments\":{\"hat\":[7,0]},")).Clips[0];
        Assert.Equal(new[]{4,0,4},clip.Cells);
        Assert.Equal((7,0),clip.Points["hat"]);
        Assert.Equal(0,clip.Cells[clip.At(20)]);
    }

    [Theory]
    [InlineData("\"cells\":[1,0]")]
    [InlineData("\"cells\":[1,0,6]")]
    [InlineData("\"attachments\":{\"hat\":[17,1]}")]
    public void InvalidEditIsRefused(string field)
        => Assert.Throws<InvalidDataException>(()=>Parse(Sample.Replace("\"blink\":{","\"blink\":{"+field+",")));

    [Fact]
    public void SavedCheckpointSurvivesUndoAndNewBranch()
    {
        var history=new ClipHistory();
        history.Start([0]);
        history.Push(new([1],1,2),0,3);
        Assert.True(history.Dirty);
        history.MarkSaved();
        history.Move(-1);
        Assert.True(history.Dirty);
        Assert.Equal(3,history.Current.Frame);
        history.Move(1);
        Assert.False(history.Dirty);
        history.Move(-1);
        history.Push(new([2],0,0),0,3);
        Assert.False(history.CanMove(1));
        Assert.True(history.Dirty);
    }
}
