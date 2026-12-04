using System.Text.Json;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Board;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Tutor;

/// <summary>What the tutor gets for one answer: its instructions and the tools it may call.</summary>
public interface ITutorSession
{
    string SystemPrompt { get; }
    IReadOnlyList<AiTool> Tools { get; }
    Task<AiToolOutcome> ExecuteAsync(string name, JsonElement input, CancellationToken cancellationToken);
}

/// <summary>Picks the session that fits a conversation (free chat or guided course).</summary>
public interface ITutorSessionFactory
{
    Task<ITutorSession> CreateAsync(Conversation conversation, TutorPromptContext context, CancellationToken cancellationToken);
}

/// <summary>The chat: the tutor's prompt and the whiteboard tools.</summary>
public sealed class ChatTutorSession : ITutorSession
{
    public ChatTutorSession(TutorPromptContext context)
    {
        SystemPrompt = TutorPromptBuilder.Build(context);
    }

    public string SystemPrompt { get; }

    public IReadOnlyList<AiTool> Tools => BoardTools.Definitions;

    public Task<AiToolOutcome> ExecuteAsync(string name, JsonElement input, CancellationToken cancellationToken) =>
        Task.FromResult(BoardTools.IsBoardTool(name)
            ? BoardTools.Execute(name, input)
            : new AiToolOutcome($"L'outil {name} n'existe pas ici.", IsError: true));
}

public sealed class TutorSessionFactory : ITutorSessionFactory
{
    private readonly INotionRepository _notions;
    private readonly IExerciseRepository _exercises;
    private readonly IConversationRepository _conversations;

    public TutorSessionFactory(INotionRepository notions, IExerciseRepository exercises, IConversationRepository conversations)
    {
        _notions = notions;
        _exercises = exercises;
        _conversations = conversations;
    }

    public async Task<ITutorSession> CreateAsync(
        Conversation conversation, TutorPromptContext context, CancellationToken cancellationToken)
    {
        if (conversation.Mode != ConversationMode.Course)
            return new ChatTutorSession(context);

        // The history replayed to the model is text only: the exercises (and their identifiers) go in the prompt,
        // so that it can still record an answer to an exercise it gave in an earlier message.
        var exercises = await _exercises.ListForConversationAsync(conversation.Id, conversation.UserId, cancellationToken);
        return new Course.CourseTutorSession(conversation, context, _notions, _exercises, _conversations, exercises);
    }
}
