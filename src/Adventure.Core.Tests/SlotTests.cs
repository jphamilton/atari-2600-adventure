using Adventure.Core;
using Xunit;

namespace Adventure.Core.Tests;

public class SlotTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(0, 4)]
    public void ResetAndSelectStickAfterBumpingAWall(int extraFramesHeld, int framesReleased)
    {
        var world = AgainstTheLeftWall();
        Run(world, Direction.Left, extraFramesHeld);
        Run(world, Direction.None, framesReleased);
        world.Reset();
        Run(world, Direction.None, 3);

        Assert.Equal(GameWorld.StartX, world.Player.X);
        Assert.Equal(GameWorld.StartY, world.Player.Y);

        world = AgainstTheLeftWall();
        Run(world, Direction.Left, extraFramesHeld);
        Run(world, Direction.None, framesReleased);
        world.Select();
        Run(world, Direction.None, 3);

        Assert.Equal(RoomCatalog.NumberRoom, world.Player.Room);
    }

    [Fact]
    public void AnEatenPlayerStaysInTheDragonAfterBumpingAWall()
    {
        var world = AgainstTheLeftWall();
        var dragon = Item(world, ObjectIds.RedDragon);
        dragon.Room = world.Player.Room;
        dragon.X = 0x40;
        dragon.Y = 0x30;
        dragon.State = GameWorld.DragonEaten;
        Run(world, Direction.Left, 3);
        dragon.Room = 0x05;
        Run(world, Direction.None, 3);

        for (var i = 0; i < 6; i++)
        {
            Run(world, Direction.None, 1);
            Assert.Equal(0x05, world.Player.Room);
            Assert.Equal(0x43, world.Player.X);
            Assert.Equal(0x26, world.Player.Y);
        }
    }

    [Fact]
    public void TheButtonAndStickDoNothingAfterAWin()
    {
        var world = new GameWorld();
        var chalice = Item(world, ObjectIds.Chalice);
        world.Player.Room = chalice.Room = 0x12;
        world.Player.X = 0x50;
        world.Player.Y = 0x40;
        chalice.X = 0x52;
        chalice.Y = 0x42;
        world.ResolveCarry(buttonDown: false);
        Run(world, Direction.None, 3);
        Assert.False(world.Active);
        var x = chalice.X;

        Run(world, Direction.Right, 3);
        world.MovePlayer(Direction.None);
        world.ResolveCarry(buttonDown: true);
        Run(world, Direction.None, 8);

        Assert.Same(chalice, world.Carried);
        Assert.Equal(x, chalice.X);
        Assert.NotNull(world.FanfareColor);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ADeadDragonBlocksWhileItIsAlwaysDisplayed(int others)
    {
        var world = CorpseToTheRight(others);

        Run(world, Direction.Right, 90);

        Assert.Equal(0x01, world.Player.Room);
        Assert.True(world.Player.X < 0x60);
    }

    [Fact]
    public void ADeadDragonCanBePassedWhenThreeObjectsTakeTurns()
    {
        var world = CorpseToTheRight(others: 2);

        Run(world, Direction.Right, 90);

        Assert.Equal(0x01, world.Player.Room);
        Assert.True(world.Player.X > 0x68);
    }

    [Fact]
    public void ThinWallsTakeTheColorsOfTheDisplayedObjects()
    {
        var world = Empty();
        world.Player.Room = 0x03;
        Run(world, Direction.None, 3);
        Assert.Equal(0x00, world.LeftThinWallColor);
        Assert.Equal(0x00, world.RightThinWallColor);

        Item(world, ObjectIds.Sword).Room = 0x03;
        Run(world, Direction.None, 3);
        Assert.Equal(0x1A, world.LeftThinWallColor);
        Assert.Equal(0x00, world.RightThinWallColor);

        Item(world, ObjectIds.WhiteKey).Room = 0x03;
        Run(world, Direction.None, 3);
        Assert.Equal(0x1A, world.LeftThinWallColor);
        Assert.Equal(0x0E, world.RightThinWallColor);
    }

    [Fact]
    public void ALoneBridgeTakesTheSecondSlot()
    {
        var world = Empty();
        world.Player.Room = 0x03;
        Item(world, ObjectIds.Bridge).Room = 0x03;

        Run(world, Direction.None, 3);

        Assert.Equal(ObjectIds.None, world.FirstSlot);
        Assert.Equal(ObjectIds.Bridge, world.SecondSlot);
        Assert.Equal(0x66, world.RightThinWallColor);
    }

    [Fact]
    public void ThreeObjectsRotateThroughTheSlots()
    {
        var world = CorpseToTheRight(others: 2);
        var seen = new HashSet<(int, int)>();
        for (var i = 0; i < 9; i++)
        {
            Run(world, Direction.None, 1);
            seen.Add((world.FirstSlot, world.SecondSlot));
        }

        Assert.Equal(3, seen.Count);
    }

    private static GameWorld AgainstTheLeftWall()
    {
        var world = new GameWorld();
        Run(world, Direction.Left, 120);
        Assert.True(world.Player.X < 0x20);
        return world;
    }

    // The top access corridor, with nothing in it but what the test adds.
    private static GameWorld CorpseToTheRight(int others)
    {
        var world = Empty();
        world.Player.Room = 0x01;
        world.Player.X = 0x40;
        world.Player.Y = 0x40;
        var dragon = Item(world, ObjectIds.YellowDragon);
        dragon.Room = 0x01;
        dragon.X = 0x60;
        dragon.Y = 0x48;
        dragon.State = GameWorld.DragonDead;
        int[] ids = [ObjectIds.BlackKey, ObjectIds.WhiteKey];
        foreach (var id in ids.Take(others))
        {
            var item = Item(world, id);
            item.Room = 0x01;
            item.Y = 0x60;
        }

        return world;
    }

    // Parks every movable object, dead or idle, in a room no test visits.
    private static GameWorld Empty()
    {
        var world = new GameWorld();
        foreach (var item in world.Objects.Where(item => item.Kind != ObjectKind.Portcullis))
        {
            item.Room = 0x17;
            if (item.Kind == ObjectKind.Dragon)
            {
                item.State = GameWorld.DragonDead;
            }
        }

        Item(world, ObjectIds.Chalice).Room = 0x18;

        // Every exit from the castle entry leads back to it, so the bat cannot leave and steal anything.
        Item(world, ObjectIds.Bat).Room = 0x12;
        return world;
    }

    private static void Run(GameWorld world, Direction direction, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            world.MovePlayer(direction);
            if (world.RunsPortals)
            {
                world.ResolveGates();
            }

            world.ResolveCarry(buttonDown: false);
        }
    }

    private static WorldObject Item(GameWorld world, int id) =>
        world.Objects.First(item => item.Id == id);
}
