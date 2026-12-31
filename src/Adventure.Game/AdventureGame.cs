using Adventure.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Adventure.Game;

public sealed class AdventureGame : Microsoft.Xna.Framework.Game
{
    private const int Scale = 1;
    private const int WindowScale = 4;

    private readonly GraphicsDeviceManager _graphics;
    private readonly GameWorld _world;
    private SpriteBatch _sprites = null!;
    private Texture2D _pixel = null!;
    private RenderTarget2D _frame = null!;
    private TiaAudio _audio = null!;
    private int _titledRoom = -1;
    private bool _resetDown;
    private bool _selectDown;
    private bool _fullscreenDown;
    private bool _suppressReset;
    private bool _applyingDisplay;

    public AdventureGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            HardwareModeSwitch = false,
            PreferredBackBufferWidth = MapGeometry.PixelWidth * WindowScale,
            PreferredBackBufferHeight = MapGeometry.VisibleHeight * WindowScale
        };
        IsFixedTimeStep = true;
        TargetElapsedTime = TimeSpan.FromSeconds(1.0 / 60.0);
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.ClientSizeChanged += OnClientSizeChanged;
        Window.Title = "Adventure";
        _world = ScenarioFile.LoadWorld();
    }

    protected override void LoadContent()
    {
        _sprites = new SpriteBatch(GraphicsDevice);
        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData([Color.White]);
        _frame = new RenderTarget2D(GraphicsDevice, MapGeometry.PixelWidth, MapGeometry.VisibleHeight);
        _audio = new TiaAudio();
    }

    protected override void UnloadContent()
    {
        _frame.Dispose();
        _audio.Dispose();
        base.UnloadContent();
    }

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        if (keyboard.IsKeyDown(Keys.Escape))
        {
            Exit();
            return;
        }

        var enterDown = keyboard.IsKeyDown(Keys.Enter);
        var altDown = keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt);
        var fullscreenDown = altDown && enterDown;
        if (fullscreenDown && !_fullscreenDown)
        {
            ToggleFullscreen();
            _suppressReset = true;
        }

        _fullscreenDown = fullscreenDown;
        if (!enterDown)
        {
            _suppressReset = false;
        }

        var resetDown = enterDown && !altDown && !_suppressReset;
        var selectDown = keyboard.IsKeyDown(Keys.Tab);
        if (resetDown && !_resetDown)
        {
            _world.Reset();
        }

        if (selectDown && !_selectDown)
        {
            _world.Select();
        }

        _resetDown = resetDown;
        _selectDown = selectDown;

        var direction = Direction.None;
        if (keyboard.IsKeyDown(Keys.Left) || keyboard.IsKeyDown(Keys.A))
        {
            direction |= Direction.Left;
        }

        if (keyboard.IsKeyDown(Keys.Right) || keyboard.IsKeyDown(Keys.D))
        {
            direction |= Direction.Right;
        }

        if (keyboard.IsKeyDown(Keys.Up) || keyboard.IsKeyDown(Keys.W))
        {
            direction |= Direction.Up;
        }

        if (keyboard.IsKeyDown(Keys.Down) || keyboard.IsKeyDown(Keys.S))
        {
            direction |= Direction.Down;
        }

        _world.MovePlayer(direction);
        if (_world.RunsPortals)
        {
            _world.ResolveGates();
        }

        _world.ResolveCarry(keyboard.IsKeyDown(Keys.Space));
        _audio.Present(_world.Audc, _world.Audf, _world.Audv);
        if (_world.CountsInput)
        {
            _world.CountFrame();
        }
        if (_world.Player.Room != _titledRoom)
        {
            _titledRoom = _world.Player.Room;
            Window.Title = $"Adventure — {_world.CurrentRoom.Name}";
        }

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.SetRenderTarget(_frame);
        DrawPlayfield();
        GraphicsDevice.SetRenderTarget(null);

        GraphicsDevice.Clear(Color.Black);
        _sprites.Begin(samplerState: SamplerState.PointClamp);
        _sprites.Draw(_frame, Letterbox(_frame.Width, _frame.Height), Color.White);
        _sprites.End();

        base.Draw(gameTime);
    }

    private void DrawPlayfield()
    {
        var room = _world.CurrentRoom;
        GraphicsDevice.Clear(AtariColor(0x08));

        _sprites.Begin(samplerState: SamplerState.PointClamp);
        if (_world.HasSurround)
        {
            DrawBitmap(ObjectSprites.Surround, _world.SurroundX, _world.SurroundY, AtariColor(0x28), pixelScale: 4);
        }

        var wall = AtariColor(_world.PlayfieldColor(room.Color));
        for (var row = 0; row < MapGeometry.Rows; row++)
        {
            for (var column = 0; column < MapGeometry.Columns; column++)
            {
                if (!room.IsWall(row, column))
                {
                    continue;
                }

                var span = MapGeometry.RowSpan(row);
                _sprites.Draw(
                    _pixel,
                    new Rectangle(
                        column * MapGeometry.CellWidth * Scale,
                        span.Top * Scale,
                        MapGeometry.CellWidth * Scale,
                        span.Height * Scale),
                    wall);
            }
        }

        if (room.LeftThinWall)
        {
            DrawThinWall(MapGeometry.LeftThinX, AtariColor(_world.LeftThinWallColor));
        }

        if (room.RightThinWall)
        {
            DrawThinWall(MapGeometry.RightThinX, AtariColor(_world.RightThinWallColor));
        }

        foreach (var item in _world.Objects)
        {
            if (item.Room != room.Id)
            {
                continue;
            }

            var graphic = item.Kind == ObjectKind.Portcullis
                ? ObjectSprites.Gate(item.State)
                : ObjectSprites.For(item.Kind, item.State);
            var pixelScale = item.Kind == ObjectKind.Bridge ? 4 : 1;
            DrawBitmap(
                graphic,
                item.X + MapGeometry.SpriteLeft(pixelScale),
                item.Y,
                AtariColor(_world.DisplayColor(item.Color)),
                pixelScale);
        }

        if (room.Id == RoomCatalog.NumberRoom)
        {
            DrawCenteredSprite(ObjectSprites.Number(_world.GameIndex), AtariColor(0xC8));
        }

        if (room.Id == 0x1E)
        {
            DrawBitmap(ObjectSprites.Author, 0x50 + MapGeometry.SpriteLeft(1), 0x69, AtariColor(_world.DisplayColor(0xCB)));
        }

        DrawMarker(_world.Player.X, _world.Player.Y, wall);
        _sprites.End();
    }

    private Rectangle Letterbox(int frameWidth, int frameHeight)
    {
        var backWidth = GraphicsDevice.PresentationParameters.BackBufferWidth;
        var backHeight = GraphicsDevice.PresentationParameters.BackBufferHeight;
        var scale = Math.Max(1, Math.Min(backWidth / frameWidth, backHeight / frameHeight));
        var width = frameWidth * scale;
        var height = frameHeight * scale;
        return new Rectangle((backWidth - width) / 2, (backHeight - height) / 2, width, height);
    }

    private void ToggleFullscreen()
    {
        _graphics.IsFullScreen = !_graphics.IsFullScreen;
        if (_graphics.IsFullScreen)
        {
            var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            _graphics.PreferredBackBufferWidth = mode.Width;
            _graphics.PreferredBackBufferHeight = mode.Height;
        }
        else
        {
            _graphics.PreferredBackBufferWidth = MapGeometry.PixelWidth * WindowScale;
            _graphics.PreferredBackBufferHeight = MapGeometry.VisibleHeight * WindowScale;
        }

        ApplyDisplay();
    }

    private void OnClientSizeChanged(object? sender, EventArgs e)
    {
        if (_applyingDisplay || _graphics.IsFullScreen)
        {
            return;
        }

        var width = Window.ClientBounds.Width;
        var height = Window.ClientBounds.Height;
        if (width < 1 || height < 1)
        {
            return;
        }

        if (width == _graphics.PreferredBackBufferWidth && height == _graphics.PreferredBackBufferHeight)
        {
            return;
        }

        _graphics.PreferredBackBufferWidth = width;
        _graphics.PreferredBackBufferHeight = height;
        ApplyDisplay();
    }

    private void ApplyDisplay()
    {
        _applyingDisplay = true;
        _graphics.ApplyChanges();
        _applyingDisplay = false;
    }

    private void DrawMarker(int x, int y, Color color)
    {
        var screenX = (x - MapGeometry.BallLeftOfCoordinate) * Scale;
        var screenY = MapGeometry.ScreenRow(y - 1) * Scale;
        _sprites.Draw(
            _pixel,
            new Rectangle(screenX, screenY, Scale * 4, Scale * 4),
            color);
    }

    private void DrawCenteredSprite(ReadOnlySpan<byte> graphic, Color color)
    {
        var minBit = 8;
        var maxBit = -1;
        var minRow = graphic.Length;
        var maxRow = -1;
        for (var row = 0; row < graphic.Length; row++)
        {
            var bits = graphic[row];
            for (var bit = 0; bit < 8; bit++)
            {
                if ((bits & (0x80 >> bit)) == 0)
                {
                    continue;
                }

                minBit = Math.Min(minBit, bit);
                maxBit = Math.Max(maxBit, bit);
                minRow = Math.Min(minRow, row);
                maxRow = Math.Max(maxRow, row);
            }
        }

        if (maxBit < 0)
        {
            return;
        }

        var width = maxBit - minBit + 1;
        var height = maxRow - minRow + 1;
        var left = (MapGeometry.PixelWidth - width) / 2;
        var top = (MapGeometry.VisibleHeight - height) / 2;
        DrawBitmap(graphic, left - minBit, MapGeometry.ScanlineTop + 1 + minRow - top, color, pixelScale: 1);
    }

    private void DrawBitmap(ReadOnlySpan<byte> graphic, int x, int y, Color color, int pixelScale = 1)
    {
        for (var row = 0; row < graphic.Length; row++)
        {
            var bits = graphic[row];
            for (var bit = 0; bit < 8; bit++)
            {
                if ((bits & (0x80 >> bit)) == 0)
                {
                    continue;
                }

                var screenX = (x + bit * pixelScale) * Scale;
                var screenY = MapGeometry.ScreenRow(y - 1 - row) * Scale;
                _sprites.Draw(_pixel, new Rectangle(screenX, screenY, Scale * pixelScale, Scale), color);
            }
        }
    }

    private void DrawThinWall(int x, Color color)
    {
        _sprites.Draw(
            _pixel,
            new Rectangle(
                (x - MapGeometry.BallLeftOfCoordinate) * Scale,
                0,
                MapGeometry.ThinWallWidth * Scale,
                MapGeometry.VisibleHeight * Scale),
            color);
    }

    private static Color AtariColor(byte color)
    {
        var (red, green, blue) = AtariPalette.Rgb(color);
        return new Color(red, green, blue);
    }
}
