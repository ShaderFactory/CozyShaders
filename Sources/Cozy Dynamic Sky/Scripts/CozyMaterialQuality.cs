namespace ShaderFactory.CozyShaders
{
    /// <summary> Material Quality of the Cozy shaders. Set on the Sky Controller. </summary>
    public enum CozyMaterialQuality
    {
        /// <summary> High on desktop and consoles, Medium on phones and tablets. </summary>
        Automatic,
        /// <summary> Everything, including the night light relief. </summary>
        High,
        /// <summary> As High, without the night light relief. </summary>
        Medium,
        /// <summary> The cheapest variant of each shader. </summary>
        Low,
    }
}