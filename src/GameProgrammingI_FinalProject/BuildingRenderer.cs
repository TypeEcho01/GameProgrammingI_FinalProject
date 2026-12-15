using System;
using System.Collections.Generic;

using GameProgrammingI_FinalProject.Util;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GameProgrammingI_FinalProject
{
    /// <summary>
    /// Draws building floors, walls and boarded-up doors. Call it inside a SpriteBatch that
    /// already has the camera transform.
    /// </summary>
    public class BuildingRenderer
    {
        private readonly IReadOnlyList<Building> buildings;

        public BuildingRenderer(IReadOnlyList<Building> buildings)
        {
            this.buildings = buildings ?? throw new ArgumentNullException(nameof(buildings));
        }

        public void Draw(SpriteBatch sb, Texture2D pixel)
        {
            // floor first, then walls
            foreach (Building building in this.buildings)
            {
                Color floor =
                (
                    (building.Searched)
                    ? (new Color(38, 42, 48))
                    : (new Color(62, 68, 80))
                );

                Shapes.DrawRect(sb, pixel, building.Interior, floor);

                foreach (Rectangle wall in building.Walls)
                {
                    if (wall == building.DoorRect)
                    {
                        // closed door: boarded-up wood
                        Shapes.DrawRect(sb, pixel, wall, new Color(139, 90, 43));

                        Rectangle plank = (wall.Width > wall.Height)
                            ? new Rectangle(wall.X, wall.Center.Y - 1, wall.Width, 2)
                            : new Rectangle(wall.Center.X - 1, wall.Y, 2, wall.Height);
                        Shapes.DrawRect(sb, pixel, plank, new Color(95, 60, 28));
                    }
                    else
                    {
                        Shapes.DrawRect(sb, pixel, wall, new Color(150, 155, 165));
                    }
                }
            }
        }
    }
}
