using Google.Protobuf.WellKnownTypes;
using LF.Application.ModelDto.Promo;
using LF.CourseService;
using LF.Infrastructure.Services.Promo;
using Mapster;
using AppDiscountType = LF.AppDomain.Models.Course.Enums.PromoCodeDiscountType;

namespace LF.WebApiTests.Common.Mapping;

public class PromoCodeReplyMappingConfigTests
{
    private static readonly DateTime ExpiresAt = new(2027, 3, 4, 5, 6, 7, DateTimeKind.Utc);
    private static readonly DateTime CreatedAt = new(2026, 5, 6, 7, 8, 9, DateTimeKind.Utc);

    private static TypeAdapterConfig CreateConfig()
    {
        var config = new TypeAdapterConfig();
        new PromoCodeReplyMappingConfig().Register(config);
        return config;
    }

    [Fact]
    public void Adapt_CreatePromoCodeDtoToCreatePromoCodeRequest_WritesAmountsAsInvariantTextAndUtcTimestamp()
    {
        var dto = new CreatePromoCodeDto
        {
            Code = "WELCOME10",
            DiscountType = AppDiscountType.Percentage,
            DiscountValue = 15.5m,
            CourseId = 4,
            ExpiresAt = new DateTime(2027, 3, 4, 5, 6, 7, DateTimeKind.Unspecified),
            MaxRedemptions = 10,
        };

        var request = dto.Adapt<CreatePromoCodeRequest>(CreateConfig());

        Assert.Equal("WELCOME10", request.Code);
        Assert.Equal(PromoCodeDiscountType.Percentage, request.DiscountType);
        Assert.Equal("15.5", request.DiscountValue);
        Assert.Equal(4, request.CourseId);
        Assert.Equal(ExpiresAt, request.ExpiresAt.ToDateTime());
        Assert.Equal(10, request.MaxRedemptions);
        Assert.Equal(0, request.CreatedByUserId);
    }

    [Fact]
    public void Adapt_CreatePromoCodeDtoToCreatePromoCodeRequest_WithoutOptionalFields_LeavesThemUnset()
    {
        var dto = new CreatePromoCodeDto
        {
            Code = "WELCOME10",
            DiscountType = AppDiscountType.FixedAmount,
            DiscountValue = 200m,
        };

        var request = dto.Adapt<CreatePromoCodeRequest>(CreateConfig());

        Assert.Equal("200", request.DiscountValue);
        Assert.Equal(PromoCodeDiscountType.FixedAmount, request.DiscountType);
        Assert.Null(request.CourseId);
        Assert.Null(request.ExpiresAt);
        Assert.Null(request.MaxRedemptions);
    }

    [Fact]
    public void Adapt_PromoCodeReplyToPromoCodeDto_ParsesAmountsAndTimestamps()
    {
        var reply = new PromoCodeReply
        {
            Id = 1,
            Code = "WELCOME10",
            DiscountType = PromoCodeDiscountType.Percentage,
            DiscountValue = "20",
            CourseId = 4,
            CourseTitle = "Intro",
            ExpiresAt = Timestamp.FromDateTime(ExpiresAt),
            MaxRedemptions = 10,
            RedemptionCount = 2,
            IsActive = true,
            CreatedAt = Timestamp.FromDateTime(CreatedAt),
        };

        var result = reply.Adapt<PromoCodeDto>(CreateConfig());

        Assert.Equal(1, result.Id);
        Assert.Equal("WELCOME10", result.Code);
        Assert.Equal(AppDiscountType.Percentage, result.DiscountType);
        Assert.Equal(20m, result.DiscountValue);
        Assert.Equal(4, result.CourseId);
        Assert.Equal("Intro", result.CourseTitle);
        Assert.Equal(ExpiresAt, result.ExpiresAt);
        Assert.Equal(10, result.MaxRedemptions);
        Assert.Equal(2, result.RedemptionCount);
        Assert.True(result.IsActive);
        Assert.Equal(CreatedAt, result.CreatedAt);
    }

    [Fact]
    public void Adapt_PromoCodeReplyToPromoCodeDto_WithUnsetOptionalFields_MapsThemAsNull()
    {
        var reply = new PromoCodeReply
        {
            Id = 1,
            Code = "WELCOME10",
            DiscountType = PromoCodeDiscountType.FixedAmount,
            DiscountValue = "300",
            CreatedAt = Timestamp.FromDateTime(CreatedAt),
        };

        var result = reply.Adapt<PromoCodeDto>(CreateConfig());

        Assert.Equal(300m, result.DiscountValue);
        Assert.Null(result.CourseId);
        Assert.Null(result.CourseTitle);
        Assert.Null(result.ExpiresAt);
        Assert.Null(result.MaxRedemptions);
        Assert.Equal(0, result.RedemptionCount);
        Assert.False(result.IsActive);
    }

    [Theory]
    [InlineData("1000", "800", "200", 1000, 800, 200)]
    [InlineData("", "", "", 0, 0, 0)]
    public void Adapt_PromoCodeValidationReplyToPromoCodeValidationDto_ParsesAmountsOrZero(
        string originalPrice,
        string discountedPrice,
        string discountAmount,
        int expectedOriginal,
        int expectedDiscounted,
        int expectedDiscount)
    {
        var reply = new PromoCodeValidationReply
        {
            IsValid = true,
            Reason = "ok",
            OriginalPrice = originalPrice,
            DiscountedPrice = discountedPrice,
            DiscountAmount = discountAmount,
        };

        var result = reply.Adapt<PromoCodeValidationDto>(CreateConfig());

        Assert.True(result.IsValid);
        Assert.Equal("ok", result.Reason);
        Assert.Equal((decimal)expectedOriginal, result.OriginalPrice);
        Assert.Equal((decimal)expectedDiscounted, result.DiscountedPrice);
        Assert.Equal((decimal)expectedDiscount, result.DiscountAmount);
    }

    [Fact]
    public void Adapt_PromoCodeValidationReplyToPromoCodeValidationDto_WithoutReason_MapsItAsNull()
    {
        var reply = new PromoCodeValidationReply { IsValid = false };

        var result = reply.Adapt<PromoCodeValidationDto>(CreateConfig());

        Assert.False(result.IsValid);
        Assert.Null(result.Reason);
        Assert.Equal(0m, result.OriginalPrice);
    }
}
