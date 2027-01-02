using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Users.Dtos;
using LingoHop.Domain.Decks;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Users.UseCases;

/// <param name="EnglishLevel"><c>A1</c>, <c>A2</c>, <c>B1</c>, <c>B2</c>, <c>C1</c> or <c>C2</c>.</param>
public sealed record UpdateEnglishLevelCommand(string EnglishLevel);

/// <summary>Changes the English level the tutor speaks at.</summary>
public sealed class UpdateEnglishLevelUseCase(
    ICurrentLearner currentLearner,
    IDeckRepository decks,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<LearnerProfileDto>> ExecuteAsync(
        UpdateEnglishLevelCommand command,
        CancellationToken cancellationToken = default)
    {
        var name = Enum.GetNames<EnglishLevel>()
            .FirstOrDefault(level => level.Equals(command.EnglishLevel, StringComparison.OrdinalIgnoreCase));
        if (name is null)
        {
            return Error.Validation(
                "user.english_level",
                $"Pick one of: {string.Join(", ", Enum.GetNames<EnglishLevel>())}.");
        }

        var user = await currentLearner.GetAsync(cancellationToken);
        user.ChangeEnglishLevel(Enum.Parse<EnglishLevel>(name));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var deckCount = await decks.CountByOwnerAsync(user.Id, cancellationToken);
        return user.ToDto(clock.Today, deckCount);
    }
}
