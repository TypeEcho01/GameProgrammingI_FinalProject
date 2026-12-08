using GameProgrammingI_MonoGameLibrary.Util;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace GameProgrammingI_FinalProject
{
    public enum GameState
    {
        Title,
        Playing,
        Paused
    }

    public class Game1 : Game
    {
        private GraphicsDeviceManager _graphics;

        // from GameProgrammingI_MonoGameLibrary
        private InputHandler _input;
        private GameConsole _console;

        private GameWorld _world;
        private Hud _hud;
        private GameState _state = GameState.Title;

        public Game1()
        {
            _graphics = new GraphicsDeviceManager(this);
            _graphics.PreferredBackBufferWidth = 1280;
            _graphics.PreferredBackBufferHeight = 720;

            Content.RootDirectory = "Content";
            IsMouseVisible = true;
        }

        protected override void Initialize()
        {
            // The library's GameConsole needs the InputHandler service, so the input goes in first.
            _input = new InputHandler(this);
            _input.UpdateOrder = -100;      // read input before anything uses it this frame
            Components.Add(_input);

            _console = new GameConsole(this);
            _console.DrawOrder = 100;       // on top of everything
            Components.Add(_console);

            _world = new GameWorld(this);
            Components.Add(_world);

            _hud = new Hud(this, _world);
            Components.Add(_hud);

            base.Initialize();

            _console.ToggleConsole();       // starts open; the ~ key opens it again for debug info
            _world.Reset();
        }

        protected override void Update(GameTime gameTime)
        {
            // Only the Playing state runs the simulation (all the components). Otherwise everything just
            // freezes and we keep the input fresh so the menu keys still work.
            if (_state == GameState.Playing)
            {
                base.Update(gameTime);
            }
            else
            {
                _input.Update(gameTime);
            }

            switch (_state)
            {
                case GameState.Title:
                    if (_input.WasKeyPressed(Keys.Enter) || _input.WasKeyPressed(Keys.Space))
                    {
                        _state = GameState.Playing;
                    }
                    else if (_input.WasKeyPressed(Keys.Q) || _input.WasKeyPressed(Keys.Escape))
                    {
                        Exit();
                    }
                    break;

                case GameState.Playing:
                    if (_world.IsGameOver)
                    {
                        // results screen
                        if (_input.WasKeyPressed(Keys.R))
                        {
                            _world.Reset();
                        }
                        else if (_input.WasKeyPressed(Keys.Q) || _input.WasKeyPressed(Keys.Escape))
                        {
                            Exit();
                        }
                        else if (_input.WasKeyPressed(Keys.T))
                        {
                            _world.Reset();                 // so the title screen shows a fresh camp, and Start begins a new run
                            _state = GameState.Title;
                        }
                    }
                    else if (_input.WasKeyPressed(Keys.Escape) || _input.WasKeyPressed(Keys.P) || !IsActive)
                    {
                        _state = GameState.Paused;
                    }
                    break;

                case GameState.Paused:
                    if (_input.WasKeyPressed(Keys.Escape) || _input.WasKeyPressed(Keys.P))
                    {
                        _state = GameState.Playing;
                    }
                    else if (_input.WasKeyPressed(Keys.R))
                    {
                        _world.Reset();
                        _state = GameState.Playing;
                    }
                    else if (_input.WasKeyPressed(Keys.Q))
                    {
                        Exit();
                    }
                    else if (_input.WasKeyPressed(Keys.T))
                    {
                        _world.Reset();                 // so the title screen shows a fresh camp, and Start begins a new run
                        _state = GameState.Title;
                    }
                    break;
            }

            _hud.State = _state;

            // debug info, visible with the ~ key
            _console.Log("Player HP", _world.Player.Health.ToString("0"));
            _console.Log("Facing (deg)", MathHelper.ToDegrees(_world.Player.FacingAngle).ToString("0"));
            _console.Log("Zombies", _world.ZombieCount.ToString());
            _console.Log("Characters", _world.Characters.Count.ToString());
        }

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(new Color(34, 40, 34));

            // draws every component: world, zombies, player, hud, console
            base.Draw(gameTime);
        }
    }
}
