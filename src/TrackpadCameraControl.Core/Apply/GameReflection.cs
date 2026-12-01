using System;
using System.Reflection;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// Reflection on objects handed in by the caller, with no game type named here, so it is unit
    /// tested with stand-ins. Handles to the game's own private members live in the mod's
    /// <c>GameInternals</c>.
    /// </summary>
    public static class GameReflection
    {
        private const BindingFlags AnyInstance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>
        /// Calls the panel's <c>SelectMod(string)</c>. The panel is looked up by its own type so
        /// a stand-in panel works in tests. Throws what the panel throws.
        /// </summary>
        public static bool SelectMod(object panel, string modName)
        {
            if (panel == null)
            {
                return false;
            }

            MethodInfo method = panel
                .GetType()
                .GetMethod("SelectMod", AnyInstance, null, new Type[] { typeof(string) }, null);
            if (method == null)
            {
                return false;
            }

            method.Invoke(panel, new object[] { modName });
            return true;
        }

        /// <summary>As <see cref="SelectMod"/>, but false instead of throwing.</summary>
        public static bool TrySelectMod(object panel, string modName)
        {
            if (panel == null || string.IsNullOrEmpty(modName))
            {
                return false;
            }

            try
            {
                return SelectMod(panel, modName);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("GameReflection.TrySelectMod", ex);
                return false;
            }
        }

        /// <summary>x, y and z of a vector held as an object.</summary>
        public static class Vectors
        {
            public static float Get(object vector, int index)
            {
                if (vector == null)
                {
                    return float.NaN;
                }

                FieldInfo f = vector.GetType().GetField(ComponentName(index));
                if (f == null)
                {
                    return float.NaN;
                }

                return (float)f.GetValue(vector);
            }

            /// <summary>Returns the vector with one component replaced (a boxed copy).</summary>
            public static object With(object vector, Type vectorType, int index, float value)
            {
                if (vector == null)
                {
                    vector = Activator.CreateInstance(vectorType);
                }

                FieldInfo f = vectorType.GetField(ComponentName(index));
                if (f == null)
                {
                    return vector;
                }

                object boxed = vector;
                f.SetValue(boxed, value);
                return boxed;
            }

            private static string ComponentName(int index)
            {
                return index == 0 ? "x"
                    : index == 1 ? "y"
                    : "z";
            }
        }
    }
}
