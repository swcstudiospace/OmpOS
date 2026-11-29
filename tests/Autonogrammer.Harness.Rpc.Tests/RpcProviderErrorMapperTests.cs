using Shouldly;
using Xunit;

namespace Autonogrammer.Harness.Rpc.Tests;

/// <summary>
/// The RPC prompt failure path renders mapped provider messages: a failure that names a known provider with
/// an HTTP status goes through the provider error mapper, anything else keeps the engine's own text.
/// </summary>
public sealed class RpcProviderErrorMapperTests
{
    [Fact]
    public void A403FromAKnownProviderMapsToAnActionableMessage()
    {
        var message = RpcProviderErrorMapper.Map(new RpcPromptError
        {
            Message = "SUBSCRIPTION_BILLING_REQUIRED",
            Provider = "muse-code",
            Model = "muse-code/muse-spark-1.3",
            HttpStatus = 403,
            Retryable = false,
        });

        message.ShouldNotBeNull();
        message.ShouldContain("muse-code");
        message.ShouldContain("403");
    }

    [Fact]
    public void AQuotaFailureNamesQuotaAndNextSteps()
    {
        var message = RpcProviderErrorMapper.Map(new RpcPromptError
        {
            Message = "quota used up for this period",
            Provider = "muse-code",
            HttpStatus = 429,
            Retryable = true,
        });

        message.ShouldNotBeNull();
        message.ShouldContain("quota");
    }

    [Fact]
    public void AnUnknownProviderKeepsTheEngineText()
    {
        RpcProviderErrorMapper.Map(new RpcPromptError
        {
            Message = "boom",
            Provider = "not-a-provider",
            HttpStatus = 403,
            Retryable = false,
        }).ShouldBeNull();
    }

    [Fact]
    public void AFailureWithoutAnHttpStatusKeepsTheEngineText()
    {
        RpcProviderErrorMapper.Map(new RpcPromptError
        {
            Message = "boom",
            Provider = "muse-code",
            HttpStatus = null,
            Retryable = false,
        }).ShouldBeNull();
    }

    [Fact]
    public void AFailureWithoutAProviderKeepsTheEngineText()
    {
        RpcProviderErrorMapper.Map(new RpcPromptError
        {
            Message = "boom",
            Provider = null,
            HttpStatus = 403,
            Retryable = false,
        }).ShouldBeNull();
    }
}
