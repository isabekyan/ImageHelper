namespace Isabekyan.ImageHelper;

/// <summary>
/// The input is not an image in a supported format or its content is corrupted.
/// </summary>
public class InvalidImageException(string message, Exception innerException) : Exception(message, innerException);
