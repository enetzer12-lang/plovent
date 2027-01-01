namespace Game.Presentation
{
    /// <summary>Decides between two opposite keys: while both are held, the one pressed last wins.</summary>
    public struct OpposingKeys
    {
        private bool negativeHeld;
        private bool positiveHeld;
        private float newest;

        /// <summary>Returns -1 or 1 while both keys are held, and otherwise the value the device reported.</summary>
        public float Resolve(bool negative, bool positive, float reported)
        {
            if (negative && !negativeHeld)
            {
                newest = -1f;
            }

            if (positive && !positiveHeld)
            {
                newest = 1f;
            }

            negativeHeld = negative;
            positiveHeld = positive;
            return negative && positive ? newest : reported;
        }
    }
}
