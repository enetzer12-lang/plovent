using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Game.Core;
using Game.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Sandbox.LagSpike
{
    /// <summary>Writes what every drawn player looks like in every frame, to find choppy motion.</summary>
    [DefaultExecutionOrder(200)]
    public sealed class SpikeTrace : MonoBehaviour
    {
        private readonly Dictionary<SpikePlayer, Vector3> late = new();
        private StreamWriter writer;

        public string Path { get; set; }

        private void Start()
        {
            writer = new StreamWriter(Path);
            writer.WriteLine("frame,time,dt,player,own,grounded,left,right,vx,vy,vz,mx,mz,sx,sy,sz,lx,ly,lz,rx,ry,rz,bx,by,bz,hips,yaw,pitch");
            RenderPipelineManager.beginContextRendering += Record;
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginContextRendering -= Record;
            writer?.Dispose();
        }

        private void LateUpdate()
        {
            foreach (SpikePlayer player in SpikePlayer.All)
            {
                late[player] = player.transform.position;
            }
        }

        private void Record(ScriptableRenderContext context, List<Camera> cameras)
        {
            foreach (KeyValuePair<SpikePlayer, PlayerView> pair in SpikeHuman.Active.Views)
            {
                SpikePlayer player = pair.Key;
                if (!player || !late.TryGetValue(player, out Vector3 read))
                {
                    continue;
                }

                PlayerState state = player.State;
                Transform body = pair.Value.transform;
                Transform hips = body.GetComponentInChildren<Borgo.CourierMotion>().transform;
                foreach (Transform part in body.GetComponentsInChildren<Transform>())
                {
                    hips = part.name == "Pelvis" ? part : hips;
                }

                Vector3 centre = body.position + body.up * 0.9f;
                Write(Time.frameCount, Time.timeAsDouble, Time.deltaTime, player.Ghost.OwnerNetworkId.Value,
                    player.CanWriteState ? 1 : 0, state.Grounded ? 1 : 0, state.Left.Attached ? 1 : 0, state.Right.Attached ? 1 : 0,
                    state.Velocity.x, state.Velocity.y, state.Velocity.z, state.MoveInput.x, state.MoveInput.z,
                    state.Position.x, state.Position.y, state.Position.z, read.x, read.y, read.z,
                    player.transform.position.x, player.transform.position.y, player.transform.position.z,
                    centre.x, centre.y, centre.z, hips.localPosition.y, body.eulerAngles.y, body.eulerAngles.x);
            }
        }

        private void Write(params double[] values)
        {
            writer.WriteLine(string.Join(",", System.Array.ConvertAll(values, value => value.ToString("0.#####", CultureInfo.InvariantCulture))));
        }
    }
}
