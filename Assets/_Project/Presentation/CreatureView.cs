using System.Collections.Generic;
using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// Draws one creature from its state. Each kind has its own view, and all share how embers glow: blue
    /// while the creature is calm, red while it winds up an attack.
    /// </summary>
    public abstract class CreatureView : MonoBehaviour
    {
        protected static readonly Color Calm = new(0.1f, 0.85f, 1f);
        protected static readonly Color Angry = new(1f, 0.12f, 0.2f);

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        /// <summary>A burst ember that is about to burn again flickers for this long before.</summary>
        private const float FlickerTime = 4f;

        private readonly List<Renderer> embers = new();
        private readonly float[] flash = new float[3];
        private MaterialPropertyBlock glow;

        protected SimulatedCreature Creature { get; private set; }
        protected CreatureTuning Tuning { get; private set; }
        protected CreatureMeshes Meshes { get; private set; }

        /// <summary>0 while it stands, 1 while it walks.</summary>
        protected float Moving { get; private set; }

        private CreatureSimulation simulation;

        public static CreatureView Create(SimulatedCreature creature, CreatureSimulation simulation, CreatureMeshes meshes, Transform parent)
        {
            var body = new GameObject(creature.Kind.ToString());
            body.transform.SetParent(parent, false);
            CreatureView view = creature.Kind switch
            {
                CreatureKind.Kilnhorn => body.AddComponent<KilnhornView>(),
                CreatureKind.Wickstrider => body.AddComponent<WickstriderView>(),
                CreatureKind.Gloamdrift => body.AddComponent<GloamdriftView>(),
                _ => body.AddComponent<LanternbackView>(),
            };
            view.Bind(creature, simulation, meshes);
            return view;
        }

        /// <summary>Lights up the weak point that was just hit.</summary>
        public void Flash(Vector3 position)
        {
            int nearest = 0;
            for (int i = 1; i < embers.Count; i++)
            {
                if ((embers[i].transform.position - position).sqrMagnitude
                    < (embers[nearest].transform.position - position).sqrMagnitude)
                {
                    nearest = i;
                }
            }

            flash[nearest] = 1f;
        }

        /// <summary>Creates all parts. The embers have to be added in the order of the rules.</summary>
        protected abstract void Build();

        /// <summary>Everything the body shows comes from the mode, the time spent in it and the distance walked.</summary>
        protected abstract void Pose(in CreatureState state, float stride);

        /// <summary>This ember powers the current attack.</summary>
        protected virtual bool Powers(in CreatureState state, int ember) => false;

        protected void AddEmber(Transform parent, Vector3 position)
        {
            embers.Add(Part("Ember", parent, Meshes.Ember, Meshes.Glow, position).GetComponent<Renderer>());
        }

        internal static Transform Part(string name, Transform parent, Mesh mesh, Material material, Vector3 position)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            if (mesh != null)
            {
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = material;
            }

            return part.transform;
        }

        /// <summary>Lays a part that runs along z between two points, without changing its length.</summary>
        internal static void Point(Transform part, Vector3 from, Vector3 to)
        {
            part.localPosition = from;
            part.localRotation = Quaternion.LookRotation(to - from, Vector3.right);
        }

        /// <summary>Lays a part that runs along z between two points, and stretches it from its own length.</summary>
        protected static void Stretch(Transform part, Vector3 from, Vector3 to, float length, float thickness = 1f)
        {
            Point(part, from, to);
            part.localScale = new Vector3(thickness, thickness, Vector3.Distance(from, to) / length);
        }

        /// <summary>Shows or hides a red mark on the ground.</summary>
        protected void Warn(Transform mark, bool shown)
        {
            mark.gameObject.SetActive(shown);
            Glow(mark.GetComponent<Renderer>(), Angry, 3f);
        }

        protected void Glow(Renderer target, Color color, float strength)
        {
            glow.SetColor(BaseColor, color);
            glow.SetColor(EmissionColor, color.linear * strength);
            target.SetPropertyBlock(glow);
        }

        private void Bind(SimulatedCreature ownCreature, CreatureSimulation ownSimulation, CreatureMeshes sharedMeshes)
        {
            Creature = ownCreature;
            simulation = ownSimulation;
            Tuning = ownSimulation.Tuning;
            Meshes = sharedMeshes;
            glow = new MaterialPropertyBlock();
            Build();
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (Creature == null)
            {
                return;
            }

            CreatureState state = Creature.Current;
            if (state.Mode == CreatureMode.Dead)
            {
                gameObject.SetActive(false);
                return;
            }

            float blend = simulation.DrawBlend;
            transform.SetPositionAndRotation(Creature.DrawnPosition(blend), Creature.DrawnRotation(blend));
            float pace = (Creature.Current.Stride - Creature.Previous.Stride) / Time.fixedDeltaTime;
            Moving = Mathf.Lerp(Moving, Mathf.Clamp01(pace / 2f), 1f - Mathf.Exp(-8f * Time.deltaTime));
            state.Drop = Creature.DrawnDrop(blend);
            Pose(state, Mathf.Lerp(Creature.Previous.Stride, Creature.Current.Stride, blend));
            DrawEmbers(state);
        }

        private void DrawEmbers(in CreatureState state)
        {
            bool windingUp = CreatureMotor.IsWindingUp(state, Tuning);
            Vector3 full = Tuning.EmberHealthOf(state.Kind);
            for (int i = 0; i < embers.Count; i++)
            {
                float health = state.Embers[i] / full[i];
                flash[i] = Mathf.MoveTowards(flash[i], 0f, Time.deltaTime * 4f);
                bool returning = health <= 0f && state.Relight > 0f && state.Relight < FlickerTime;
                embers[i].enabled = health > 0f || returning;
                if (returning)
                {
                    float back = 1f - state.Relight / FlickerTime;
                    embers[i].transform.localScale = Vector3.one * (0.2f + 0.5f * back);
                    Glow(embers[i], Calm, (0.3f + 1.2f * back) * (Mathf.PerlinNoise(Time.time * 9f, i) > 0.45f ? 1f : 0.2f));
                    continue;
                }

                bool powers = Powers(state, i);
                float pulse = 1f + 0.18f * Mathf.Sin(Time.time * (windingUp ? 22f : 3f) + i) + (powers ? 0.45f : 0f);
                Color color = windingUp || powers ? Angry : Calm;
                float strength = Mathf.Lerp(1.6f, 3.2f, health);
                if (state.Alive && state.IsShut(i))
                {
                    // Behind armour it only smoulders, so that an open one stands out.
                    pulse *= 0.8f;
                    color *= 0.45f;
                    strength = 0.5f;
                }

                embers[i].transform.localScale = Vector3.one * (pulse * Mathf.Lerp(0.75f, 1f, health) + 0.35f * flash[i]);
                color = Color.Lerp(color, Color.white, flash[i]);
                Glow(embers[i], color, strength + 5f * flash[i]);
            }
        }
    }
}
