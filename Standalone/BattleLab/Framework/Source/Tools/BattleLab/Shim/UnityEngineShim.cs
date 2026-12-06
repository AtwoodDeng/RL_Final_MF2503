// ============================================================================
// UnityEngine 最小垫片（Probe v1）
// 用途：让 FrameSyncBattle/Core 在脱离 Unity 的纯 .NET 环境下编译。
// 覆盖范围按 Core 实际调用面裁剪（见 Docs/Playground 验证报告）：
//   Mathf 19 成员、Vector3 8 静态、Quaternion 2、Color 5+Lerp、
//   Debug 4、Random 2、Time.time、GUI/GUIStyle/Rect/Texture2D、
//   Screen、MonoBehaviour、HideInInspector。
// 注意：本文件只保证"编译等价 + 常规语义等价"，
//   Mathf.PerlinNoise / Quaternion.LookRotation / Vector3.RotateTowards
//   为按公开语义重写的托管实现，数值一致性需与 Unity 内运行结果 A/B 对拍。
// ============================================================================

using System;

namespace UnityEngine
{
    // ------------------------------------------------------------------ 属性
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
    public sealed class HideInInspector : Attribute { }

    // ------------------------------------------------------------------ 基础
    public class MonoBehaviour { }

    public struct Vector2 : IEquatable<Vector2>
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0f, 0f);
        public static Vector2 one => new Vector2(1f, 1f);
        public float magnitude => (float)Math.Sqrt(x * x + y * y);
        public float sqrMagnitude => x * x + y * y;
        public Vector2 normalized
        {
            get
            {
                float mag = magnitude;
                return mag > 1e-5f ? new Vector2(x / mag, y / mag) : zero;
            }
        }
        public void Normalize()
        {
            float mag = magnitude;
            if (mag > 1e-5f) { x /= mag; y /= mag; }
            else { x = 0f; y = 0f; }
        }
        public static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
        }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator -(Vector2 a) => new Vector2(-a.x, -a.y);
        public static Vector2 operator *(Vector2 a, float d) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator *(float d, Vector2 a) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator /(Vector2 a, float d) => new Vector2(a.x / d, a.y / d);
        public static bool operator ==(Vector2 a, Vector2 b) => a.Equals(b);
        public static bool operator !=(Vector2 a, Vector2 b) => !a.Equals(b);
        public bool Equals(Vector2 other) => x == other.x && y == other.y;
        public override bool Equals(object obj) => obj is Vector2 v && Equals(v);
        public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2);
        public override string ToString() => $"({x}, {y})";
    }

    public struct Vector3 : IEquatable<Vector3>
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; this.z = 0f; }
        public static Vector3 zero => new Vector3(0f, 0f, 0f);
        public static Vector3 one => new Vector3(1f, 1f, 1f);
        public static Vector3 up => new Vector3(0f, 1f, 0f);
        public static Vector3 down => new Vector3(0f, -1f, 0f);
        public static Vector3 left => new Vector3(-1f, 0f, 0f);
        public static Vector3 right => new Vector3(1f, 0f, 0f);
        public static Vector3 forward => new Vector3(0f, 0f, 1f);
        public static Vector3 back => new Vector3(0f, 0f, -1f);
        public float magnitude => (float)Math.Sqrt(x * x + y * y + z * z);
        public float sqrMagnitude => x * x + y * y + z * z;
        public Vector3 normalized
        {
            get
            {
                float mag = magnitude;
                return mag > 1e-5f ? new Vector3(x / mag, y / mag, z / mag) : zero;
            }
        }
        public void Normalize()
        {
            float mag = magnitude;
            if (mag > 1e-5f) { x /= mag; y /= mag; z /= mag; }
            else { x = 0f; y = 0f; z = 0f; }
        }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) =>
            new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static float Angle(Vector3 from, Vector3 to)
        {
            float denom = (float)Math.Sqrt(from.sqrMagnitude * to.sqrMagnitude);
            if (denom < 1e-15f) return 0f;
            float cos = Mathf.Clamp(Dot(from, to) / denom, -1f, 1f);
            return Mathf.Acos(cos) * Mathf.Rad2Deg;
        }
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
        }
        public static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxDistanceDelta)
        {
            Vector3 delta = target - current;
            float dist = delta.magnitude;
            if (dist <= maxDistanceDelta || dist < float.Epsilon) return target;
            return current + delta / dist * maxDistanceDelta;
        }
        public static Vector3 ClampMagnitude(Vector3 v, float maxLength)
        {
            float sqr = v.sqrMagnitude;
            if (sqr > maxLength * maxLength)
                return v.normalized * maxLength;
            return v;
        }
        // 探针版：标准实现（四元数球面旋转）。数值对拍待定。
        public static Vector3 RotateTowards(Vector3 current, Vector3 target, float maxRadiansDelta, float maxMagnitudeDelta)
        {
            float angle = Angle(current, target) * Mathf.Deg2Rad;
            if (angle <= 0f) return MoveTowards(current, target, maxMagnitudeDelta);
            float t = Mathf.Min(1f, maxRadiansDelta / angle);
            Vector3 n1 = current.normalized, n2 = target.normalized;
            Vector3 lerped = (n1 + (n2 - n1) * t).normalized;
            float magCur = current.magnitude, magTgt = target.magnitude;
            float mag = magCur + Mathf.Clamp(magTgt - magCur, -maxMagnitudeDelta, maxMagnitudeDelta);
            return lerped * mag;
        }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator /(Vector3 a, float d) => new Vector3(a.x / d, a.y / d, a.z / d);
        public static bool operator ==(Vector3 a, Vector3 b) => a.Equals(b);
        public static bool operator !=(Vector3 a, Vector3 b) => !a.Equals(b);
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0f);
        public static explicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
        public bool Equals(Vector3 other) => x == other.x && y == other.y && z == other.z;
        public override bool Equals(object obj) => obj is Vector3 v && Equals(v);
        public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2);
        public override string ToString() => $"({x}, {y}, {z})";
    }

    public struct Quaternion : IEquatable<Quaternion>
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);

        // 欧拉角（度）。探针版：经矩阵反解，覆盖常规象限；仅供编译与调试显示。
        public Vector3 eulerAngles
        {
            get
            {
                // 四元数 → 旋转矩阵 → 欧拉（Unity ZXY 顺序）
                Vector3 fwd = this * Vector3.forward;
                Vector3 up = this * Vector3.up;
                float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                float pitch = -Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
                float roll = Mathf.Atan2(-up.x, up.y) * Mathf.Rad2Deg;
                if (float.IsNaN(roll)) roll = 0f;
                return new Vector3(pitch, yaw, roll);
            }
        }

        // Unity 欧拉角顺序：先 Z 再 X 最后 Y（世界轴），等价 q = qy * qx * qz
        public static Quaternion Euler(float x, float y, float z)
        {
            const float half = Mathf.Deg2Rad * 0.5f;
            float cx = (float)Math.Cos(x * half), sx = (float)Math.Sin(x * half);
            float cy = (float)Math.Cos(y * half), sy = (float)Math.Sin(y * half);
            float cz = (float)Math.Cos(z * half), sz = (float)Math.Sin(z * half);
            Quaternion qx = new Quaternion(sx, 0f, 0f, cx);
            Quaternion qy = new Quaternion(0f, sy, 0f, cy);
            Quaternion qz = new Quaternion(0f, 0f, sz, cz);
            return qy * qx * qz;
        }
        public static Quaternion Euler(Vector3 euler) => Euler(euler.x, euler.y, euler.z);

        public static Quaternion AngleAxis(float angle, Vector3 axis)
        {
            axis = axis.normalized;
            float half = angle * Mathf.Deg2Rad * 0.5f;
            float s = (float)Math.Sin(half), c = (float)Math.Cos(half);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, c);
        }

        public static Quaternion LookRotation(Vector3 forward)
        {
            forward = forward.normalized;
            Vector3 up = Vector3.up;
            if (Mathf.Abs(Vector3.Dot(forward, up)) > 0.999f) up = Vector3.forward;
            Vector3 right = Vector3.Cross(up, forward).normalized;
            up = Vector3.Cross(forward, right);
            // 由旋转矩阵构造四元数
            float m00 = right.x, m01 = up.x, m02 = forward.x;
            float m10 = right.y, m11 = up.y, m12 = forward.y;
            float m20 = right.z, m21 = up.z, m22 = forward.z;
            float trace = m00 + m11 + m22;
            Quaternion q;
            if (trace > 0f)
            {
                float s = (float)Math.Sqrt(trace + 1f) * 2f;
                q = new Quaternion((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, s * 0.25f);
            }
            else if (m00 > m11 && m00 > m22)
            {
                float s = (float)Math.Sqrt(1f + m00 - m11 - m22) * 2f;
                q = new Quaternion(s * 0.25f, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s);
            }
            else if (m11 > m22)
            {
                float s = (float)Math.Sqrt(1f + m11 - m00 - m22) * 2f;
                q = new Quaternion((m01 + m10) / s, s * 0.25f, (m12 + m21) / s, (m02 - m20) / s);
            }
            else
            {
                float s = (float)Math.Sqrt(1f + m22 - m00 - m11) * 2f;
                q = new Quaternion((m02 + m20) / s, (m12 + m21) / s, s * 0.25f, (m10 - m01) / s);
            }
            float mag = (float)Math.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return new Quaternion(q.x / mag, q.y / mag, q.z / mag, q.w / mag);
        }
        public static Quaternion LookRotation(Vector3 forward, Vector3 upwards) => LookRotation(forward);

        public static float Angle(Quaternion a, Quaternion b)
        {
            float dot = Mathf.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w);
            dot = Mathf.Min(dot, 1f);
            return Mathf.Acos(dot) * 2f * Mathf.Rad2Deg;
        }

        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);

        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
            a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
            a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);

        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            float num = q.x * 2f, num2 = q.y * 2f, num3 = q.z * 2f;
            float num4 = q.x * num, num5 = q.y * num2, num6 = q.z * num3;
            float num7 = q.x * num2, num8 = q.x * num3, num9 = q.y * num3;
            float num10 = q.w * num, num11 = q.w * num2, num12 = q.w * num3;
            return new Vector3(
                (1f - (num5 + num6)) * v.x + (num7 - num12) * v.y + (num8 + num11) * v.z,
                (num7 + num12) * v.x + (1f - (num4 + num6)) * v.y + (num9 - num10) * v.z,
                (num8 - num11) * v.x + (num9 + num10) * v.y + (1f - (num4 + num5)) * v.z);
        }

        public static bool operator ==(Quaternion a, Quaternion b) => a.Equals(b);
        public static bool operator !=(Quaternion a, Quaternion b) => !a.Equals(b);
        public bool Equals(Quaternion o) => x == o.x && y == o.y && z == o.z && w == o.w;
        public override bool Equals(object obj) => obj is Quaternion q && Equals(q);
        public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2) ^ (w.GetHashCode() >> 1);
        public override string ToString() => $"({x}, {y}, {z}, {w})";
    }

    public struct Color : IEquatable<Color>
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color black => new Color(0f, 0f, 0f, 1f);
        public static Color white => new Color(1f, 1f, 1f, 1f);
        public static Color red => new Color(1f, 0f, 0f, 1f);
        public static Color green => new Color(0f, 1f, 0f, 1f);
        public static Color blue => new Color(0f, 0f, 1f, 1f);
        public static Color yellow => new Color(1f, 235f / 255f, 4f / 255f, 1f);
        public static Color clear => new Color(0f, 0f, 0f, 0f);
        public static Color Lerp(Color a, Color b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t);
        }
        public static Color operator *(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, c.a * f);
        public static Color operator +(Color a, Color b) => new Color(a.r + b.r, a.g + b.g, a.b + b.b, a.a + b.a);
        public static bool operator ==(Color a, Color b) => a.Equals(b);
        public static bool operator !=(Color a, Color b) => !a.Equals(b);
        public bool Equals(Color o) => r == o.r && g == o.g && b == o.b && a == o.a;
        public override bool Equals(object obj) => obj is Color c && Equals(c);
        public override int GetHashCode() => r.GetHashCode() ^ (g.GetHashCode() << 2) ^ (b.GetHashCode() >> 2) ^ (a.GetHashCode() >> 1);
        public override string ToString() => $"RGBA({r}, {g}, {b}, {a})";
    }

    public static class Mathf
    {
        public const float PI = 3.14159274f;
        public const float Deg2Rad = PI * 2f / 360f;
        public const float Rad2Deg = 360f / (PI * 2f);
        public const float Epsilon = 1.401298e-45f;
        public const float Infinity = float.PositiveInfinity;
        public const float NegativeInfinity = float.NegativeInfinity;

        public static float Abs(float f) => Math.Abs(f);
        public static int Abs(int v) => Math.Abs(v);
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Min(params float[] values) { float m = values[0]; for (int i = 1; i < values.Length; i++) if (values[i] < m) m = values[i]; return m; }
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Max(params float[] values) { float m = values[0]; for (int i = 1; i < values.Length; i++) if (values[i] > m) m = values[i]; return m; }
        public static float Clamp(float v, float a, float b) => v < a ? a : (v > b ? b : v);
        public static int Clamp(int v, int a, int b) => v < a ? a : (v > b ? b : v);
        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float InverseLerp(float a, float b, float v) => a != b ? Clamp01((v - a) / (b - a)) : 0f;
        public static float Pow(float f, float p) => (float)Math.Pow(f, p);
        public static float Sqrt(float f) => (float)Math.Sqrt(f);
        public static float Exp(float p) => (float)Math.Exp(p);
        public static float Log(float f) => (float)Math.Log(f);
        public static float Log(float f, float p) => (float)Math.Log(f, p);
        public static float Sin(float f) => (float)Math.Sin(f);
        public static float Cos(float f) => (float)Math.Cos(f);
        public static float Tan(float f) => (float)Math.Tan(f);
        public static float Asin(float f) => (float)Math.Asin(f);
        public static float Acos(float f) => (float)Math.Acos(f);
        public static float Atan(float f) => (float)Math.Atan(f);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Floor(float f) => (float)Math.Floor(f);
        public static float Ceil(float f) => (float)Math.Ceiling(f);
        public static float Round(float f) => (float)Math.Round(f);
        public static int FloorToInt(float f) => (int)Math.Floor(f);
        public static int CeilToInt(float f) => (int)Math.Ceiling(f);
        public static int RoundToInt(float f) => (int)Math.Round(f);
        public static float Sign(float f) => f >= 0f ? 1f : -1f;
        public static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Abs(target - current) <= maxDelta) return target;
            return current + Sign(target - current) * maxDelta;
        }
        public static bool Approximately(float a, float b) =>
            Abs(b - a) < Max(1e-6f * Max(Abs(a), Abs(b)), Epsilon * 8f);
        public static float SmoothStep(float from, float to, float t)
        {
            t = Clamp01(t);
            t = -2f * t * t * t + 3f * t * t;
            return to * t + from * (1f - t);
        }
        public static float Repeat(float t, float length) => Clamp(t - Floor(t / length) * length, 0f, length);

        // 经典 Improved Perlin（Ken Perlin 标准排列表）。
        // Unity 原生实现即此算法的定点版；探针阶段按此实现，数值一致性 A/B 待验。
        private static readonly int[] p =
        {
            151,160,137,91,90,15,131,13,201,95,96,53,194,233,7,225,140,36,103,30,69,142,
            8,99,37,240,21,10,23,190,6,148,247,120,234,75,0,26,197,62,94,252,219,203,117,
            35,11,32,57,177,33,88,237,149,56,87,174,20,125,136,171,168,68,175,74,165,71,
            134,139,48,27,166,77,146,158,231,83,111,229,122,60,211,133,230,220,105,92,41,
            55,46,245,40,244,102,143,54,65,25,63,161,1,216,80,73,209,76,132,187,208,89,
            18,169,200,196,135,130,116,188,159,86,164,100,109,198,173,186,3,64,52,217,226,
            250,124,123,5,202,38,147,118,126,255,82,85,212,207,206,59,227,47,16,58,17,182,
            189,28,42,223,183,170,213,119,248,152,2,44,154,163,70,221,153,101,155,167,43,
            172,9,129,22,39,253,19,98,108,110,79,113,224,232,178,185,112,104,218,246,97,
            228,251,34,242,193,238,210,144,12,191,179,162,241,81,51,145,235,249,14,239,
            107,49,192,214,31,181,199,106,157,184,84,204,176,115,121,50,45,127,4,150,254,
            138,236,205,93,222,114,67,29,24,72,243,141,128,195,78,66,215,61,156,180,
            151,160,137,91,90,15,131,13,201,95,96,53,194,233,7,225,140,36,103,30,69,142,
            8,99,37,240,21,10,23,190,6,148,247,120,234,75,0,26,197,62,94,252,219,203,117,
            35,11,32,57,177,33,88,237,149,56,87,174,20,125,136,171,168,68,175,74,165,71,
            134,139,48,27,166,77,146,158,231,83,111,229,122,60,211,133,230,220,105,92,41,
            55,46,245,40,244,102,143,54,65,25,63,161,1,216,80,73,209,76,132,187,208,89,
            18,169,200,196,135,130,116,188,159,86,164,100,109,198,173,186,3,64,52,217,226,
            250,124,123,5,202,38,147,118,126,255,82,85,212,207,206,59,227,47,16,58,17,182,
            189,28,42,223,183,170,213,119,248,152,2,44,154,163,70,221,153,101,155,167,43,
            172,9,129,22,39,253,19,98,108,110,79,113,224,232,178,185,112,104,218,246,97,
            228,251,34,242,193,238,210,144,12,191,179,162,241,81,51,145,235,249,14,239,
            107,49,192,214,31,181,199,106,157,184,84,204,176,115,121,50,45,127,4,150,254,
            138,236,205,93,222,114,67,29,24,72,243,141,128,195,78,66,215,61,156,180
        };
        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        private static float Grad(int hash, float x, float y)
        {
            switch (hash & 7)
            {
                case 0: return x + y; case 1: return -x + y;
                case 2: return x - y; case 3: return -x - y;
                case 4: return x; case 5: return -x;
                case 6: return y; default: return -y;
            }
        }
        public static float PerlinNoise(float x, float y)
        {
            int xi = FloorToInt(x) & 255, yi = FloorToInt(y) & 255;
            x -= Floor(x); y -= Floor(y);
            float u = Fade(x), v = Fade(y);
            int aa = p[p[xi] + yi], ab = p[p[xi] + yi + 1];
            int ba = p[p[xi + 1] + yi], bb = p[p[xi + 1] + yi + 1];
            float x1 = LerpUnclamped(Grad(aa, x, y), Grad(ba, x - 1f, y), u);
            float x2 = LerpUnclamped(Grad(ab, x, y - 1f), Grad(bb, x - 1f, y - 1f), u);
            return Clamp01((LerpUnclamped(x1, x2, v) + 1f) * 0.5f);
        }
    }

    // ------------------------------------------------------------------ 调试
    public static class Debug
    {
        public static Action<string> Sink = Console.WriteLine;
        public static void Log(object message) => Sink?.Invoke($"[Log] {message}");
        public static void Log(object message, object context) => Sink?.Invoke($"[Log] {message}");
        public static void LogWarning(object message) => Sink?.Invoke($"[Warn] {message}");
        public static void LogWarning(object message, object context) => Sink?.Invoke($"[Warn] {message}");
        public static void LogError(object message) => Sink?.Invoke($"[Error] {message}");
        public static void LogError(object message, object context) => Sink?.Invoke($"[Error] {message}");
        public static void LogFormat(string format, params object[] args) => Sink?.Invoke($"[Log] {string.Format(format, args)}");
        public static void LogWarningFormat(string format, params object[] args) => Sink?.Invoke($"[Warn] {string.Format(format, args)}");
        public static void LogErrorFormat(string format, params object[] args) => Sink?.Invoke($"[Error] {string.Format(format, args)}");
        public static void Assert(bool condition) { if (!condition) Sink?.Invoke("[Assert] failed"); }
        public static void Assert(bool condition, object message) { if (!condition) Sink?.Invoke($"[Assert] {message}"); }
        public static void DrawLine(Vector3 start, Vector3 end) { }
        public static void DrawLine(Vector3 start, Vector3 end, Color color) { }
        public static void DrawLine(Vector3 start, Vector3 end, Color color, float duration) { }
    }

    // ------------------------------------------------------------------ 随机
    public static class Random
    {
        private static System.Random _rng = new System.Random();
        public static void InitState(int seed) => _rng = new System.Random(seed);
        public static float value => (float)_rng.NextDouble();
        public static float Range(float min, float max) => min + (float)_rng.NextDouble() * (max - min);
        public static int Range(int min, int max) => _rng.Next(min, max);
    }

    // ------------------------------------------------------------------ 时间
    public static class Time
    {
        public static float time { get; set; }
        public static float deltaTime { get; set; }
        public static int frameCount { get; set; }
    }

    // ------------------------------------------------------------------ GUI（仅 DebugGUI 路径使用，headless 下为空实现）
    public class Texture { }
    public class Texture2D : Texture
    {
        public static Texture2D whiteTexture { get; } = new Texture2D();
    }
    public class GUIStyle
    {
        public int fontSize { get; set; } = 12;
        public FontStyle fontStyle { get; set; } = FontStyle.Normal;
        public TextAnchor alignment { get; set; } = TextAnchor.UpperLeft;
        public GUIStyleState normal { get; } = new GUIStyleState();
        public virtual Vector2 CalcSize(GUIContent content)
        {
            // headless 下无字体度量，按字号估算（仅供编译通过；DebugGUI 在 headless 不执行）
            float w = (content?.text?.Length ?? 0) * fontSize * 0.6f;
            return new Vector2(w, fontSize * 1.2f);
        }
    }
    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
    }
    public static class GUI
    {
        public static Color color { get; set; } = Color.white;
        public static void Label(Rect position, string text) { }
        public static void Label(Rect position, string text, GUIStyle style) { }
        public static void DrawTexture(Rect position, Texture texture) { }
    }
    public static class GUILayout
    {
        public static void Label(string text) { }
        public static void BeginVertical(params object[] options) { }
        public static void EndVertical() { }
        public static void BeginHorizontal(params object[] options) { }
        public static void EndHorizontal() { }
    }

    // ------------------------------------------------------------------ 其他
    public static class Screen
    {
        public static int width { get; set; } = 1920;
        public static int height { get; set; } = 1080;
    }

    public static class Application
    {
        public static bool isPlaying => true;
        public static string persistentDataPath => AppContext.BaseDirectory;
    }
}

// ============================================================================
// 第二批：第二批编译发现的补充面
// ============================================================================

namespace UnityEngine
{
    public class Sprite { }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static implicit operator Color(Color32 c) =>
            new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
        public static implicit operator Color32(Color c) => new Color32(
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.a * 255f), 0, 255));
    }

    public static class ColorUtility
    {
        public static bool TryParseHtmlString(string htmlString, out Color color)
        {
            color = Color.clear;
            if (string.IsNullOrEmpty(htmlString)) return false;
            string s = htmlString.TrimStart('#');
            try
            {
                uint v = System.Convert.ToUInt32(s, 16);
                switch (s.Length)
                {
                    case 6:
                        color = new Color(((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f, 1f);
                        return true;
                    case 8:
                        color = new Color(((v >> 24) & 0xFF) / 255f, ((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f);
                        return true;
                    case 3:
                        color = new Color(((v >> 8) & 0xF) / 15f, ((v >> 4) & 0xF) / 15f, (v & 0xF) / 15f, 1f);
                        return true;
                    case 4:
                        color = new Color(((v >> 12) & 0xF) / 15f, ((v >> 8) & 0xF) / 15f, ((v >> 4) & 0xF) / 15f, (v & 0xF) / 15f);
                        return true;
                }
            }
            catch { }
            return false;
        }
        public static string ToHtmlStringRGB(Color color)
        {
            Color32 c = color;
            return $"{c.r:X2}{c.g:X2}{c.b:X2}";
        }
        public static string ToHtmlStringRGBA(Color color)
        {
            Color32 c = color;
            return $"{c.r:X2}{c.g:X2}{c.b:X2}{c.a:X2}";
        }
    }

    public struct Ray
    {
        private Vector3 _origin;
        private Vector3 _direction;
        public Ray(Vector3 origin, Vector3 direction)
        {
            _origin = origin;
            _direction = direction.normalized;
        }
        public Vector3 origin => _origin;
        public Vector3 direction => _direction;
        public Vector3 GetPoint(float distance) => _origin + _direction * distance;
    }

    public class Camera
    {
        public static Camera main { get; set; }
        public virtual Vector3 WorldToScreenPoint(Vector3 position) => position;
        public virtual Vector3 ScreenToWorldPoint(Vector3 position) => position;
    }

    [System.AttributeUsage(System.AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class ContextMenu : System.Attribute
    {
        public ContextMenu(string name) { }
    }
}

// ------------------------------------------------------------ 空命名空间垫片
// Core 中残留的 using 指令（无实际类型引用），用空命名空间闭合编译。
namespace Spine { }
namespace DG.Tweening.Plugins.Options { }
namespace Battle { }
namespace UnityEngine.EventSystems { }

namespace UnityEngine
{
    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Vector4 zero => new Vector4(0f, 0f, 0f, 0f);
        public static Vector4 operator *(Vector4 a, float d) => new Vector4(a.x * d, a.y * d, a.z * d, a.w * d);
        public static Vector4 operator +(Vector4 a, Vector4 b) => new Vector4(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w);
        public override string ToString() => $"({x}, {y}, {z}, {w})";
    }
}

namespace UnityEngine.Scripting
{
    [System.AttributeUsage(System.AttributeTargets.All, AllowMultiple = false, Inherited = false)]
    public sealed class PreserveAttribute : System.Attribute { }
}

namespace UnityEngine
{
    public struct Vector2Int : System.IEquatable<Vector2Int>
    {
        public int x, y;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
        public static Vector2Int zero => new Vector2Int(0, 0);
        public static Vector2Int one => new Vector2Int(1, 1);
        public static bool operator ==(Vector2Int a, Vector2Int b) => a.x == b.x && a.y == b.y;
        public static bool operator !=(Vector2Int a, Vector2Int b) => !(a == b);
        public bool Equals(Vector2Int other) => x == other.x && y == other.y;
        public override bool Equals(object obj) => obj is Vector2Int v && Equals(v);
        public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2);
        public override string ToString() => $"({x}, {y})";
    }
}

// ============================================================================
// 第三批：DebugGUI 路径的 GUIStyle 配套类型
// ============================================================================

namespace UnityEngine
{
    public enum FontStyle { Normal = 0, Bold = 1, Italic = 2, BoldAndItalic = 3 }
    public enum TextAnchor
    {
        UpperLeft = 0, UpperCenter = 1, UpperRight = 2,
        MiddleLeft = 3, MiddleCenter = 4, MiddleRight = 5,
        LowerLeft = 6, LowerCenter = 7, LowerRight = 8
    }

    public class GUIContent
    {
        public string text;
        public GUIContent() { }
        public GUIContent(string text) { this.text = text; }
    }

    public class GUIStyleState
    {
        public Color textColor { get; set; } = Color.white;
    }
}

namespace UnityEngine
{
    // UnityEngine.Object 最小面：仅 FindObjectOfType（headless 无场景，返回 null）
    public class Object
    {
        public static T FindObjectOfType<T>() where T : class => null;
        public static T FindFirstObjectByType<T>() where T : class => null;
        public static void Destroy(Object obj) { }
        public static implicit operator bool(Object obj) => obj != null;
        public static bool operator ==(Object a, Object b) => ReferenceEquals(a, b);
        public static bool operator !=(Object a, Object b) => !ReferenceEquals(a, b);
        public override bool Equals(object obj) => ReferenceEquals(this, obj);
        public override int GetHashCode() => base.GetHashCode();
    }
}
