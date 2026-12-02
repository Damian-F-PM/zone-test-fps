namespace Strefa.Inventory
{
    /// <summary>
    /// Wybór wskazanego wzrokiem punktu z histerezą: nowy punkt trzeba wskazać dokładnie (kąt ≤ select),
    /// a wskazany zostaje, dopóki kąt nie przekroczy release. Drobny ruch głowy nie gasi wskazania.
    /// </summary>
    public static class GazePick
    {
        /// <param name="angles">Kąt od kierunku patrzenia do każdego punktu (float.MaxValue = brak punktu).</param>
        /// <param name="current">Indeks wskazany w poprzedniej klatce albo -1.</param>
        /// <returns>Indeks wskazanego punktu albo -1.</returns>
        public static int Choose(float[] angles, int current, float select, float release)
        {
            int best = -1;
            float bestAngle = select;
            for (int i = 0; i < angles.Length; i++)
                if (angles[i] <= bestAngle) { bestAngle = angles[i]; best = i; }
            if (best >= 0) return best;
            if (current >= 0 && current < angles.Length && angles[current] <= release) return current;
            return -1;
        }
    }
}
