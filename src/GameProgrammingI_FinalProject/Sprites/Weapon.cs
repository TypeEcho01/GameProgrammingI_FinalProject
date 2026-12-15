using System;
using System.Collections.Generic;

using Microsoft.Xna.Framework;

namespace GameProgrammingI_FinalProject.Sprites
{
    /// <summary>
    /// A hitscan gun. Firing instantly traces a ray from the shooter's muzzle along the
    /// direction the shooter is currently facing and damages the first enemy it touches.
    /// Power-up guns reuse the same class: a shotgun fires several randomly spread pellets,
    /// and a piercing gun's ray keeps going through several enemies.
    /// </summary>
    public class Weapon
    {
        public string Name { get; private set; }
        public float Damage { get; private set; }
        public float Range { get; private set; }

        /// <summary>Seconds between shots.</summary>
        public float FireInterval { get; private set; }

        public int Pellets { get; private set; }            // rays per shot
        public float SpreadRadians { get; private set; }    // each ray is rotated by a random amount up to this
        public int Pierce { get; private set; }             // how many enemies one ray can hit

        private float cooldown;
        private readonly List<RayHit> pierceHits = new List<RayHit>();

        public bool IsReady => (this.cooldown <= 0f);

        public Weapon(float damage, float range, float fireInterval, string name = "Rifle", int pellets = 1, float spreadDegrees = 0f, int pierce = 1)
        {
            this.Name = name;
            this.Damage = damage;
            this.Range = range;
            this.FireInterval = fireInterval;
            this.Pellets = Math.Max(1, pellets);
            this.SpreadRadians = MathHelper.ToRadians(spreadDegrees);
            this.Pierce = Math.Max(1, pierce);
            this.cooldown = 0f;
        }

        public void Update(float dt)
        {
            if (this.cooldown > 0f)
            {
                this.cooldown -= dt;
            }
        }

        public bool TryFire(Character shooter)
        {
            if (!this.IsReady || !shooter.IsNormalStatus)
            {
                return false;
            }

            this.cooldown = this.FireInterval;

            Vector2 muzzle = shooter.Muzzle;
            float damage = (this.Damage * shooter.DamageMultiplier);

            for (int i = 0; i < this.Pellets; i++)
            {
                float angle = shooter.FacingAngle;
                if (this.SpreadRadians > 0f)
                {
                    angle += (float)(((shooter.World.Random.NextDouble() * 2.0) - 1.0) * this.SpreadRadians);
                }

                Vector2 direction = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));

                if (this.Pierce <= 1)
                {
                    RayHit hit = shooter.World.Raycast(muzzle, direction, this.Range, shooter);

                    if (hit.DidHit)
                    {
                        shooter.DealDamage(hit.Character, damage);
                    }

                    shooter.World.AddTracer(muzzle, hit.Point);
                }
                else
                {
                    Vector2 end = shooter.World.RaycastPierce(muzzle, direction, this.Range, shooter, this.Pierce, this.pierceHits);

                    foreach (RayHit hit in this.pierceHits)
                    {
                        shooter.DealDamage(hit.Character, damage);
                    }

                    shooter.World.AddTracer(muzzle, end);
                }
            }

            return true;
        }
    }
}
