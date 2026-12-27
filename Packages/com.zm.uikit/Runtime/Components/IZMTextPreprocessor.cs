namespace ZM.UIKit.Components
{
    /// <summary>
    /// Pluggable text preprocessor stage (e.g. Arabic RTL shaping / BiDi reordering or custom rich-text macros)
    /// executed inside <see cref="ZMText"/>'s preprocessing pipeline.
    /// </summary>
    public interface IZMTextPreprocessor
    {
        string Process(string input, bool isRightToLeft);
    }
}
