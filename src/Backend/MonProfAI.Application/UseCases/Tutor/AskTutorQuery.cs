using System.Text.Json.Nodes;
using MediatR;

namespace MonProfAI.Application.UseCases.Tutor;

/// <summary>
/// A student's question in one of his conversations (see <c>OpenConversationCommand</c>). Streams the answer as
/// text chunks and whiteboard actions, in the order the tutor produced them. The question and the answer (text and
/// board) are saved, and the latest messages are replayed to the model as context.
/// </summary>
/// <param name="Images">Pictures sent with the question (a capture of the student's sheet, a photo of his copy).
/// Read by the model for this answer only; never stored.</param>
/// <exception cref="Conversations.ConversationNotFoundException">The conversation is not one of the student's.</exception>
/// <param name="Documents">Names of the course documents this message joins (<c>AttachCourseDocumentsCommand</c>), shown in the saved message.</param>
public sealed record AskTutorQuery(
    Guid UserId, Guid ConversationId, string Message, IReadOnlyList<Interfaces.AiImage>? Images = null,
    IReadOnlyList<string>? Documents = null)
    : IStreamRequest<TutorStreamItem>;

/// <summary>One piece of the tutor's answer: text, a whiteboard action, or a course event (exercise, hint, result).</summary>
public sealed record TutorStreamItem(string? Text = null, JsonObject? Board = null, JsonObject? Course = null);

/// <param name="Role">"user" or "assistant".</param>
public sealed record TutorTurn(string Role, string Content);
