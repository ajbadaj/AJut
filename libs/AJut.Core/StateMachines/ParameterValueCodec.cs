// AJut.Core leaves nullable reference types off, and this code is written with them on
#nullable enable

namespace AJut.StateMachines
{
    using System;
    using System.Runtime.CompilerServices;

    /// <summary>
    /// Packs a parameter value into the one <see cref="long"/> a <see cref="StateMachine"/> keeps for it, and back out
    /// again, with no boxing. Supports bool, int, long, float and any enum.
    /// </summary>
    internal static class ParameterValueCodec
    {
        /// <summary>Whether <typeparamref name="T"/> is a type a parameter can hold</summary>
        public static bool IsSupported<T> () where T : struct
        {
            return typeof(T) == typeof(bool)
                || typeof(T) == typeof(int)
                || typeof(T) == typeof(long)
                || typeof(T) == typeof(float)
                || typeof(T).IsEnum;
        }

        /// <summary>Packs <paramref name="value"/> into a long</summary>
        public static long Encode<T> (T value) where T : struct
        {
            // Every typeof and SizeOf test below is a constant once T is known, so the JIT keeps only the one branch
            //  that applies and none of this costs anything at runtime. Unsafe.As reads the value's own bits as the
            //  matching primitive, which is what lets an enum of any underlying type go through without boxing.
            if (typeof(T) == typeof(bool))
            {
                return Unsafe.As<T, bool>(ref value) ? 1L : 0L;
            }

            if (typeof(T) == typeof(float))
            {
                return BitConverter.SingleToInt32Bits(Unsafe.As<T, float>(ref value));
            }

            switch (Unsafe.SizeOf<T>())
            {
                case sizeof(byte): return Unsafe.As<T, byte>(ref value);
                case sizeof(short): return Unsafe.As<T, short>(ref value);
                case sizeof(int): return Unsafe.As<T, int>(ref value);
                default: return Unsafe.As<T, long>(ref value);
            }
        }

        /// <summary>Unpacks a value <see cref="Encode"/> packed</summary>
        public static T Decode<T> (long encoded) where T : struct
        {
            T value = default;
            if (typeof(T) == typeof(bool))
            {
                Unsafe.As<T, bool>(ref value) = encoded != 0L;
                return value;
            }

            if (typeof(T) == typeof(float))
            {
                Unsafe.As<T, float>(ref value) = BitConverter.Int32BitsToSingle((int)encoded);
                return value;
            }

            switch (Unsafe.SizeOf<T>())
            {
                case sizeof(byte): Unsafe.As<T, byte>(ref value) = (byte)encoded; break;
                case sizeof(short): Unsafe.As<T, short>(ref value) = (short)encoded; break;
                case sizeof(int): Unsafe.As<T, int>(ref value) = (int)encoded; break;
                default: Unsafe.As<T, long>(ref value) = encoded; break;
            }

            return value;
        }
    }
}
