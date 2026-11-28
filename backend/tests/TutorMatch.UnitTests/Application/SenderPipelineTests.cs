using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.UnitTests.Application;

public class SenderPipelineTests
{
    // ----- Request mẫu dùng trong test -----
    public sealed record CreatePostCommand(string Title, decimal Fee) : ICommand<long>;

    internal sealed class CreatePostHandler(CallLog log) : ICommandHandler<CreatePostCommand, long>
    {
        public Task<Result<long>> Handle(CreatePostCommand request, CancellationToken cancellationToken)
        {
            log.Calls.Add("handler");
            return Task.FromResult<Result<long>>(100L);
        }
    }

    internal sealed class CreatePostValidator : AbstractValidator<CreatePostCommand>
    {
        public CreatePostValidator()
        {
            RuleFor(c => c.Title).NotEmpty().WithMessage("Tiêu đề không được để trống.");
            RuleFor(c => c.Fee).GreaterThan(0).WithMessage("Học phí phải lớn hơn 0.");
        }
    }

    public sealed record ClosePostCommand(long PostId) : ICommand;

    internal sealed class ClosePostHandler : ICommandHandler<ClosePostCommand>
    {
        public Task<Result> Handle(ClosePostCommand request, CancellationToken cancellationToken) =>
            Task.FromResult(request.PostId > 0
                ? Result.Success()
                : Result.Failure(Error.NotFound("Post.NotFound", "Không tìm thấy bài đăng.")));
    }

    public sealed record UnhandledQuery : IQuery<int>;

    public sealed class CallLog
    {
        public List<string> Calls { get; } = [];
    }

    internal sealed class TracingBehavior<TRequest, TResponse>(CallLog log) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
        {
            log.Calls.Add("before");
            var response = await next();
            log.Calls.Add("after");
            return response;
        }
    }

    private static ServiceProvider BuildProvider(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<CallLog>();
        services.AddMessaging();
        configure?.Invoke(services);
        services.AddApplicationFromAssembly(typeof(SenderPipelineTests).Assembly);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    [Fact]
    public async Task Send_ValidCommand_ReachesHandler()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new CreatePostCommand("Tìm gia sư Toán 12", 250_000));

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(100L);
        provider.GetRequiredService<CallLog>().Calls.ShouldContain("handler");
    }

    [Fact]
    public async Task Send_InvalidCommand_ReturnsValidationError_AndSkipsHandler()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new CreatePostCommand("", -1));

        result.IsFailure.ShouldBeTrue();
        var validation = result.Error.ShouldBeOfType<ValidationError>();
        validation.Errors.Select(e => e.Code).ShouldBe(["Title", "Fee"], ignoreOrder: true);
        provider.GetRequiredService<CallLog>().Calls.ShouldNotContain("handler");
    }

    [Fact]
    public async Task Send_CommandWithoutValue_ReturnsHandlerResult()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new ClosePostCommand(0));

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task Behaviors_WrapHandler_InRegistrationOrder()
    {
        await using var provider = BuildProvider(s =>
            s.AddTransient(typeof(IPipelineBehavior<,>), typeof(TracingBehavior<,>)));
        await using var scope = provider.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        await sender.Send(new CreatePostCommand("Gia sư IELTS", 300_000));

        provider.GetRequiredService<CallLog>().Calls.ShouldBe(["before", "handler", "after"]);
    }

    [Fact]
    public async Task Send_WithoutHandler_ThrowsDescriptiveException()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var ex = await Should.ThrowAsync<InvalidOperationException>(() => sender.Send(new UnhandledQuery()));
        ex.Message.ShouldContain(nameof(UnhandledQuery));
    }
}
