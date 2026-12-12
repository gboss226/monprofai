namespace MonProfAI.Application.Interfaces;

/// <summary>A photo taken with the phone, on its way to the computer.</summary>
public sealed record PhotoDropImage(string MediaType, byte[] Data);

public enum PhotoDropState
{
    /// <summary>Opened, the phone has not sent the photo yet.</summary>
    Waiting,
    /// <summary>The photo is there (and is handed over once).</summary>
    Received,
    /// <summary>Unknown, expired, not his, or already taken.</summary>
    Gone,
}

/// <summary>
/// « Scanne pour prendre la photo avec ton téléphone »: the computer opens a drop (a secret token in a QR code), the phone
/// sends a photo to it without logging in, the computer takes it once. Short-lived and kept in memory only.
/// </summary>
public interface IPhotoDropStore
{
    (string Token, DateTime ExpiresAt) Open(Guid userId);

    /// <returns>False when the drop is unknown, expired or already has its photo.</returns>
    bool Put(string token, PhotoDropImage image);

    /// <summary>The photo when it is there, then the drop is closed.</summary>
    PhotoDropState Take(Guid userId, string token, out PhotoDropImage? image);
}
