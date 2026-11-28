using TutorMatch.SharedKernel.Events;
using TutorMatch.SharedKernel.Primitives;

namespace TutorMatch.UnitTests.SharedKernel;

public class EntityTests
{
    private sealed class Post : AggregateRoot
    {
        public Post(long id) : base(id)
        {
        }

        public void Publish() => Raise(new PostPublished(Id));
    }

    private sealed class OtherAggregate(long id) : AggregateRoot(id);

    private sealed record PostPublished(long PostId) : DomainEvent;

    [Fact]
    public void Entities_WithSameTypeAndId_AreEqual()
    {
        (new Post(1) == new Post(1)).ShouldBeTrue();
    }

    [Fact]
    public void Entities_WithDifferentType_AreNotEqual()
    {
        new Post(1).Equals(new OtherAggregate(1)).ShouldBeFalse();
    }

    [Fact]
    public void TransientEntities_AreOnlyEqualByReference()
    {
        var a = new Post(0);
        var b = new Post(0);

        a.IsTransient.ShouldBeTrue();
        (a == b).ShouldBeFalse();
        (a == a).ShouldBeTrue();
    }

    [Fact]
    public void AggregateRoot_CollectsAndClearsDomainEvents()
    {
        var post = new Post(7);

        post.Publish();

        post.DomainEvents.Single().ShouldBeOfType<PostPublished>().PostId.ShouldBe(7);
        post.ClearDomainEvents();
        post.DomainEvents.ShouldBeEmpty();
    }
}
