using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.CourseDocuments;

namespace MonProfAI.Application.UseCases.PhotoDrops;

public sealed class PhotoDropException(string message) : Exception(message);

public sealed record PhotoDropDto(string Token, DateTime ExpiresAt);

/// <summary>The computer opens a drop for a photo taken with the phone.</summary>
public sealed record OpenPhotoDropCommand(Guid UserId) : IRequest<PhotoDropDto>;

public class OpenPhotoDropCommandHandler(IPhotoDropStore store) : IRequestHandler<OpenPhotoDropCommand, PhotoDropDto>
{
    public Task<PhotoDropDto> Handle(OpenPhotoDropCommand request, CancellationToken cancellationToken)
    {
        var (token, expiresAt) = store.Open(request.UserId);
        return Task.FromResult(new PhotoDropDto(token, expiresAt));
    }
}

/// <summary>The phone sends the photo (no login: the token is the key). Only a picture, 10 MB at most.</summary>
/// <returns>False when the drop is unknown, expired or already filled.</returns>
public sealed record SendPhotoDropCommand(string Token, string FileName, string? ContentType, byte[] Data) : IRequest<bool>;

public class SendPhotoDropCommandHandler(IPhotoDropStore store) : IRequestHandler<SendPhotoDropCommand, bool>
{
    public const int MaxBytes = 10 * 1024 * 1024;

    public Task<bool> Handle(SendPhotoDropCommand request, CancellationToken cancellationToken)
    {
        if (request.Data.Length == 0)
            throw new PhotoDropException("La photo est vide.");
        if (request.Data.Length > MaxBytes)
            throw new PhotoDropException("La photo dépasse 10 Mo.");
        var type = CourseDocumentRules.ImageType(request.Data)
                   ?? throw new PhotoDropException("Ce fichier n'est pas une photo lisible : envoie un JPEG ou un PNG.");
        return Task.FromResult(store.Put(request.Token, new PhotoDropImage(type, request.Data)));
    }
}

public sealed record PhotoDropResult(PhotoDropState State, string? MediaType = null, byte[]? Data = null);

/// <summary>The computer asks whether the photo has come; it gets it once.</summary>
public sealed record TakePhotoDropQuery(Guid UserId, string Token) : IRequest<PhotoDropResult>;

public class TakePhotoDropQueryHandler(IPhotoDropStore store) : IRequestHandler<TakePhotoDropQuery, PhotoDropResult>
{
    public Task<PhotoDropResult> Handle(TakePhotoDropQuery request, CancellationToken cancellationToken)
    {
        var state = store.Take(request.UserId, request.Token, out var image);
        return Task.FromResult(new PhotoDropResult(state, image?.MediaType, image?.Data));
    }
}
