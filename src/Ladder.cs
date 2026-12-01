using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace BuildTweaks
{
    // Smooth ladders (the user, 2026-11-30): the game's step ladders are a stack of step boxes plus AutoJumpLedge
    // triggers that throw you up in a little jump every half second. On a built ladder we skip that jump and turn the
    // ladder into a ramp: while you are on it, your body passes through the step boxes and your feet follow a straight
    // line from the foot of the ladder to the edge of its top step. Walking forward climbs, walking back goes down,
    // like on a steep ramp. The game keeps thinking you are on the ground, so the legs keep walking, there is no fall
    // animation and no fall damage. Other ledges (dungeons, the world) are left alone.
    [HarmonyPatch]
    internal static class Ladder
    {
        private const float MaxAlong = 2.0f;      // m/s along the ladder while walking (vertical comes from the slope)
        private const float MaxAlongRun = 2.8f;   // while running
        private const float Lead = 0.5f;          // the ramp starts this far (m) in front of the lowest step, on the ground
        private const float ScanEvery = 0.2f;     // seconds between looks for ladders around you
        private const float ScanRadius = 4f;
        private const float PullRate = 12f;       // per second: how fast the feet are drawn back onto the line
        private const float Catch = 0.9f;        // how far (m) your feet may be from the ramp line to be put on it

        private class Ramp
        {
            public Transform T;
            public List<Collider> Solid = new List<Collider>();
            public float Sign;      // +1/-1: which way local z goes up the ladder
            public float U0, U1;    // along-ladder coordinate of the foot and of the top step's edge
            public float Y1;        // local height of the top step
            public float HalfX;
            public bool Ok;
        }

        private static readonly Dictionary<Piece, Ramp> Ramps = new Dictionary<Piece, Ramp>();
        private static readonly List<Ramp> Near = new List<Ramp>();
        private static readonly List<Piece> Found = new List<Piece>();
        private static Ramp _on;
        private static float _scanAt;
        private static Collider _body;

        [HarmonyPatch(typeof(AutoJumpLedge), "OnTriggerStay"), HarmonyPrefix]
        private static bool Stay(AutoJumpLedge __instance, Collider collider)
        {
            if (!Plugin.SmoothLadders.Value) return true;
            Player p = collider.GetComponent<Player>();
            if (p == null || p != Player.m_localPlayer) return true;
            Piece piece = __instance.GetComponentInParent<Piece>();
            if (piece == null) return true;   // only built ladders
            return !Get(piece).Ok;
        }

        private static Ramp Get(Piece piece)
        {
            Ramp r;
            if (Ramps.TryGetValue(piece, out r) && r.T != null) return r;
            r = new Ramp { T = piece.transform };
            Ramps[piece] = r;
            if (piece.GetComponentInChildren<AutoJumpLedge>() == null) return r;   // not a ladder
            // the step boxes: solid box colliders square with the piece (the slanted side rails are not steps)
            Vector3 lowC = Vector3.zero, lowH = Vector3.zero, highC = Vector3.zero, highH = Vector3.zero;
            float lowY = float.MaxValue, highY = float.MinValue;
            foreach (Collider c in piece.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue;
                r.Solid.Add(c);
                BoxCollider b = c as BoxCollider;
                if (b == null || Quaternion.Angle(b.transform.rotation, r.T.rotation) > 5f) continue;
                Vector3 lc = r.T.InverseTransformPoint(b.transform.TransformPoint(b.center));
                Vector3 h = r.T.InverseTransformVector(b.transform.TransformVector(b.size * 0.5f));
                h = new Vector3(Mathf.Abs(h.x), Mathf.Abs(h.y), Mathf.Abs(h.z));
                if (lc.y < lowY) { lowY = lc.y; lowC = lc; lowH = h; }
                if (lc.y > highY) { highY = lc.y; highC = lc; highH = h; }
            }
            if (r.Solid.Count == 0 || highY - lowY < 0.3f || Mathf.Abs(highC.z - lowC.z) < 0.3f)
            {
                Plugin.Log.LogInfo("[ladder] " + piece.name + " has no step boxes I understand, left as the game makes it");
                return r;
            }
            r.Sign = Mathf.Sign(highC.z - lowC.z);
            r.U0 = lowC.z * r.Sign - lowH.z;          // the foot: the outer edge of the lowest step, on the ground
            r.U1 = highC.z * r.Sign - highH.z;        // the lower edge of the top step
            r.Y1 = highC.y + highH.y;                 // the top step's surface
            r.HalfX = Mathf.Max(lowH.x, highH.x);
            r.Ok = r.U1 > r.U0 + 0.2f;
            Plugin.Debug("[ladder] " + piece.name + ": ramp from u " + r.U0.ToString("0.00") + " to " + r.U1.ToString("0.00") + ", top " + r.Y1.ToString("0.00") + ", " + r.Solid.Count + " solid parts");
            return r;
        }

        [HarmonyPatch(typeof(Character), "UpdateMotion"), HarmonyPostfix]
        private static void Climb(Character __instance, Rigidbody ___m_body, bool ___m_running, Vector3 ___m_moveDir,
            ref float ___m_lastGroundTouch, ref float ___m_maxAirAltitude)
        {
            if (__instance != Player.m_localPlayer) return;
            if (!Plugin.SmoothLadders.Value || __instance.IsDead() || __instance.IsAttached() || __instance.IsSwimming() || __instance.IsDebugFlying())
            {
                Off();
                return;
            }
            Scan(___m_body.position);
            float lineY = 0f;
            Ramp r = null;
            if (_on != null && Fits(_on, ___m_body.position, true, out lineY)) r = _on;
            else foreach (Ramp n in Near) if (Fits(n, ___m_body.position, false, out lineY)) { r = n; break; }
            if (r == null)
            {
                Off();
                return;
            }
            On(r, __instance);
            // walk as usual across the ladder; along it, at most MaxAlong; the height follows the line
            Vector3 v = ___m_body.linearVelocity;
            Vector3 axis = r.T.forward * r.Sign;
            axis.y = 0f;
            axis.Normalize();
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            float along = Vector3.Dot(flat, axis);
            float max = ___m_running ? MaxAlongRun : MaxAlong;
            float clamped = Mathf.Clamp(along, -max, max);
            flat += axis * (clamped - along);
            if (___m_moveDir.sqrMagnitude < 0.01f) flat = Vector3.zero;   // standing still: stay put, no sliding down the slope
            float targetY = r.T.TransformPoint(new Vector3(0f, lineY, 0f)).y;
            // smooth height: the slope's own rise for the speed along it, plus a soft pull back onto the line,
            // plus what gravity will take this physics step (a hard snap every step made the body jitter)
            float slope = r.Y1 / (r.U1 - r.U0);
            float rise = lineY > 0f ? Vector3.Dot(flat, axis) * slope : 0f;   // flat ground before the first step
            float pull = Mathf.Clamp((targetY - ___m_body.position.y) * PullRate, -3f, 3f);
            float vy = rise + pull + (___m_body.useGravity ? -Physics.gravity.y * Time.fixedDeltaTime : 0f);
            ___m_body.linearVelocity = new Vector3(flat.x, vy, flat.z);
            ___m_lastGroundTouch = 0f;                            // walking legs, no fall animation
            ___m_maxAirAltitude = ___m_body.position.y;           // no fall damage from the ladder
        }

        // the ladders around you, looked up a few times a second
        private static void Scan(Vector3 at)
        {
            if (Time.fixedTime < _scanAt) return;
            _scanAt = Time.fixedTime + ScanEvery;
            Near.Clear();
            Found.Clear();
            Piece.GetAllPiecesInRadius(at, ScanRadius, Found);
            foreach (Piece p in Found)
            {
                if (p == null) continue;
                Ramp r = Get(p);
                if (r.Ok) Near.Add(r);
            }
            if (_on != null && _on.T == null) Off();
        }

        // are your feet over this ladder, and near enough its line? lineY: the line's local height there
        private static bool Fits(Ramp r, Vector3 pos, bool already, out float lineY)
        {
            lineY = 0f;
            if (r.T == null) return false;
            Vector3 feet = r.T.InverseTransformPoint(pos);
            float u = feet.z * r.Sign;
            if (Mathf.Abs(feet.x) > r.HalfX + 0.3f || u < r.U0 - Lead || u >= r.U1) return false;
            lineY = Mathf.Lerp(0f, r.Y1, Mathf.Clamp01((u - r.U0) / (r.U1 - r.U0)));
            return already || Mathf.Abs(feet.y - lineY) <= Catch;
        }

        private static void On(Ramp r, Character c)
        {
            if (_on == r) return;
            Off();
            _body = c.GetComponent<CapsuleCollider>();
            if (_body == null) return;
            foreach (Collider s in r.Solid) if (s != null) Physics.IgnoreCollision(_body, s, true);
            _on = r;
            Plugin.Debug("[ladder] on the ramp of " + r.T.name);
        }

        private static void Off()
        {
            if (_on == null) return;
            if (_body != null) foreach (Collider s in _on.Solid) if (s != null) Physics.IgnoreCollision(_body, s, false);
            Plugin.Debug("[ladder] off the ramp of " + (_on.T != null ? _on.T.name : "a ladder"));
            _on = null;
        }
    }
}
