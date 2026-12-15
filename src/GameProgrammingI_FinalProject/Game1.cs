using System;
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
        Paused,
        MissionEnd,         // results screen after extraction or failure
        PerkSelect          // choosing an upgrade between missions
    }

    public class Game1 : Game
    {
        private GraphicsDeviceManager _graphics;

        // from GameProgrammingI_MonoGameLibrary
        private InputHandler _input;
        private GameConsole _console;

        private GameWorld _world;
        private Hud _hud;
        private Campaign _campaign;
        private bool _resultHandled;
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

            _campaign = new Campaign();

            _hud = new Hud(this, _world);
            _hud.Campaign = _campaign;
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
                    UpdateTitle();
                    break;

                case GameState.Playing:
                    UpdatePlaying();
                    break;

                case GameState.Paused:
                    UpdatePaused();
                    break;

                case GameState.MissionEnd:
                    UpdateMissionEnd();
                    break;

                case GameState.PerkSelect:
                    UpdatePerkSelect();
                    break;
            }

            _hud.State = _state;

            LogDebugInfo();
        }

        // ---- one method per game state ----

        private void UpdateTitle()
        {
            if (_input.WasKeyPressed(Keys.Enter) || _input.WasKeyPressed(Keys.Space))
            {
                if (_campaign.HasSavedRun)
                {
                    ContinueRun();
                }
                else
                {
                    StartNewRun();
                }
            }
            else if (_input.WasKeyPressed(Keys.N))
            {
                StartNewRun();
            }
            else if (_input.WasKeyPressed(Keys.Q) || _input.WasKeyPressed(Keys.Escape))
            {
                Exit();
            }
        }

        private void UpdatePlaying()
        {
            if (_world.IsGameOver)
            {
                if (!_resultHandled)
                {
                    _campaign.OnMissionEnded(_world);       // advances and saves the run (or ends it)
                    _resultHandled = true;
                }

                _state = GameState.MissionEnd;
            }
            else if (_input.WasKeyPressed(Keys.Escape) || _input.WasKeyPressed(Keys.P) || !IsActive)
            {
                _state = GameState.Paused;
            }
        }

        /// <summary>Handles the frozen results screen after the mission simulation has stopped.</summary>
        private void UpdateMissionEnd()
        {
            if (_world.MissionCleared && _input.WasKeyPressed(Keys.Enter))
            {
                _campaign.RollPerkChoices();
                _state = GameState.PerkSelect;
            }
            else if (!_world.MissionCleared && _input.WasKeyPressed(Keys.R))
            {
                StartNewRun();
            }
            else if (_input.WasKeyPressed(Keys.Q) || _input.WasKeyPressed(Keys.Escape))
            {
                Exit();
            }
            else if (_input.WasKeyPressed(Keys.T))
            {
                ReturnToTitle();
            }
        }

        private void UpdatePerkSelect()
        {
            int choice = -1;
            if (_input.WasKeyPressed(Keys.D1) || _input.WasKeyPressed(Keys.NumPad1)) { choice = 0; }
            else if (_input.WasKeyPressed(Keys.D2) || _input.WasKeyPressed(Keys.NumPad2)) { choice = 1; }
            else if (_input.WasKeyPressed(Keys.D3) || _input.WasKeyPressed(Keys.NumPad3)) { choice = 2; }

#if !XBOX360
            int cardWidth = Math.Min(330, (_graphics.PreferredBackBufferWidth - 100) / 3);
            int cardHeight = 250;
            int gap = 22;
            int totalWidth = (cardWidth * 3) + (gap * 2);
            int startX = (_graphics.PreferredBackBufferWidth - totalWidth) / 2;
            int top = 190;
            Microsoft.Xna.Framework.Point mouse = _input.MouseState.Position;
            _hud.HoveredPerkIndex = -1;
            for (int i = 0; i < _campaign.PerkChoices.Count; i++)
            {
                Rectangle card = new Rectangle(startX + (i * (cardWidth + gap)), top, cardWidth, cardHeight);
                if (card.Contains(mouse))
                {
                    _hud.HoveredPerkIndex = i;
                    if (_input.MouseState.LeftButton == ButtonState.Pressed && _input.PreviousMouseState.LeftButton == ButtonState.Released)
                    {
                        choice = i;
                    }
                    break;
                }
            }
#endif

            if (choice >= 0 && choice < _campaign.PerkChoices.Count)
            {
                _campaign.ChoosePerk(choice);
                _hud.HoveredPerkIndex = -1;
                BeginMission();
            }
        }

        private void UpdatePaused()
        {
            if (_input.WasKeyPressed(Keys.Escape) || _input.WasKeyPressed(Keys.P))
            {
                _state = GameState.Playing;
            }
            else if (_input.WasKeyPressed(Keys.R))
            {
                StartNewRun();
            }
            else if (_input.WasKeyPressed(Keys.Q))
            {
                Exit();
            }
            else if (_input.WasKeyPressed(Keys.T))
            {
                ReturnToTitle();
            }
        }

        private void StartNewRun()
        {
            _campaign.StartNewRun();
            BeginMission();
        }

        private void ContinueRun()
        {
            _campaign.ContinueRun();

            if (_campaign.Run.PerkPending)
            {
                _campaign.RollPerkChoices();                // the last mission was cleared but its upgrade wasn't picked yet
                _state = GameState.PerkSelect;
            }
            else
            {
                BeginMission();
            }
        }

        /// <summary>Starts the mission the current run is up to, with the perks picked so far.</summary>
        private void BeginMission()
        {
            _world.StartMission(_campaign.Run.MissionNumber, new PerkEffects(_campaign.Run.Perks), _campaign.Run.Garrison);
            _resultHandled = false;
            _state = GameState.Playing;
        }

        private void ReturnToTitle()
        {
            _world.Reset();                 // so the title screen shows a fresh camp
            _state = GameState.Title;
        }

        /// <summary>Debug info, visible with the ~ key.</summary>
        private void LogDebugInfo()
        {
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
