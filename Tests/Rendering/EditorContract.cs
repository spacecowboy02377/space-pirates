using System;

// Public static, parameterless entrypoints required by Unity -executeMethod.
public static class EditorContract
{
    public static readonly Action Prepare = Solar.BuildGame.Prepare;
    public static readonly Action Windows = Solar.BuildGame.Windows;
    public static readonly Action Validate = Solar.BuildGame.Validate;
}
