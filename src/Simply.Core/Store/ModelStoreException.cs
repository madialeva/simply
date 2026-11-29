namespace Simply.Core.Store;

/// <summary>
/// Reports a problem with the model catalog, the models directory or a download, with a message meant for the user.
/// </summary>
public sealed class ModelStoreException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ModelStoreException"/> class.
    /// </summary>
    public ModelStoreException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModelStoreException"/> class with a message.
    /// </summary>
    /// <param name="message">What went wrong and, when possible, how to fix it.</param>
    public ModelStoreException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModelStoreException"/> class with a message and its cause.
    /// </summary>
    /// <param name="message">What went wrong and, when possible, how to fix it.</param>
    /// <param name="innerException">The exception that caused this one.</param>
    public ModelStoreException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
