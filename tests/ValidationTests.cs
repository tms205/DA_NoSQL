using System.ComponentModel.DataAnnotations;
using VietFilm.ViewModels;
using Xunit;

namespace VietFilm.Tests;

public sealed class ValidationTests
{
    private static List<ValidationResult> ValidateModel(object model)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(model, serviceProvider: null, items: null);
        Validator.TryValidateObject(model, context, results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void RegisterInput_Valid_PassesValidation()
    {
        var input = new RegisterInput
        {
            Username = "minhanh",
            Email = "minhanh@example.com",
            FullName = "Nguyễn Minh Anh",
            Password = "Password@123",
            ConfirmPassword = "Password@123"
        };

        var errors = ValidateModel(input);
        Assert.Empty(errors);
    }

    [Fact]
    public void RegisterInput_MismatchedPassword_FailsValidation()
    {
        var input = new RegisterInput
        {
            Username = "minhanh",
            Email = "minhanh@example.com",
            FullName = "Nguyễn Minh Anh",
            Password = "Password@123",
            ConfirmPassword = "DifferentPassword"
        };

        var errors = ValidateModel(input);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RegisterInput.ConfirmPassword)));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("ab")]
    public void RegisterInput_ShortUsername_FailsValidation(string shortUsername)
    {
        var input = new RegisterInput
        {
            Username = shortUsername,
            Email = "minhanh@example.com",
            FullName = "Nguyễn Minh Anh",
            Password = "Password@123",
            ConfirmPassword = "Password@123"
        };

        var errors = ValidateModel(input);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RegisterInput.Username)));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("test@")]
    public void RegisterInput_InvalidEmail_FailsValidation(string invalidEmail)
    {
        var input = new RegisterInput
        {
            Username = "validuser",
            Email = invalidEmail,
            FullName = "Nguyễn Minh Anh",
            Password = "Password@123",
            ConfirmPassword = "Password@123"
        };

        var errors = ValidateModel(input);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RegisterInput.Email)));
    }

    [Fact]
    public void LoginInput_EmptyFields_FailsValidation()
    {
        var input = new LoginInput { Identity = "", Password = "" };
        var errors = ValidateModel(input);
        Assert.Equal(2, errors.Count);
    }

    [Fact]
    public void MovieInput_Valid_PassesValidation()
    {
        var input = new MovieInput
        {
            Title = "Mắt Biếc",
            ReleaseYear = 2019,
            RuntimeMinutes = 117,
            Type = "movie",
            Genres = "Tình cảm, Chính kịch",
            Director = "Victor Vũ",
            Cast = "Trần Nghĩa, Trúc Anh",
            Summary = "Chuyện tình đơn phương kéo dài nhiều năm của Ngạn dành cho Hà Lan.",
            Published = true
        };

        var errors = ValidateModel(input);
        Assert.Empty(errors);
    }

    [Fact]
    public void MovieInput_InvalidYear_FailsValidation()
    {
        var input = new MovieInput
        {
            Title = "Phim Tương Lai",
            ReleaseYear = 2200,
            Genres = "Khoa học viễn tưởng",
            Director = "Đạo diễn A",
            Summary = "Nội dung phim viễn tưởng thế kỷ 23 dài trên mười ký tự."
        };

        var errors = ValidateModel(input);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(MovieInput.ReleaseYear)));
    }

    [Fact]
    public void ChangePasswordInput_Valid_PassesValidation()
    {
        var input = new ChangePasswordInput
        {
            CurrentPassword = "OldPassword@123",
            NewPassword = "NewPassword@456",
            ConfirmPassword = "NewPassword@456"
        };
        var errors = ValidateModel(input);
        Assert.Empty(errors);
    }

    [Fact]
    public void ChangePasswordInput_MismatchedConfirm_FailsValidation()
    {
        var input = new ChangePasswordInput
        {
            CurrentPassword = "OldPassword@123",
            NewPassword = "NewPassword@456",
            ConfirmPassword = "WrongPassword"
        };
        var errors = ValidateModel(input);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(ChangePasswordInput.ConfirmPassword)));
    }

    [Fact]
    public void ChangePasswordInput_ShortPassword_FailsValidation()
    {
        var input = new ChangePasswordInput
        {
            CurrentPassword = "OldPassword@123",
            NewPassword = "123",
            ConfirmPassword = "123"
        };
        var errors = ValidateModel(input);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(ChangePasswordInput.NewPassword)));
    }

    [Fact]
    public void ForgotPasswordInput_Valid_PassesValidation()
    {
        var input = new ForgotPasswordInput { Email = "user@vietfilm.vn" };
        var errors = ValidateModel(input);
        Assert.Empty(errors);
    }

    [Fact]
    public void ForgotPasswordInput_InvalidEmail_FailsValidation()
    {
        var input = new ForgotPasswordInput { Email = "not-an-email" };
        var errors = ValidateModel(input);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(ForgotPasswordInput.Email)));
    }

    [Fact]
    public void VerifyOtpInput_Valid_PassesValidation()
    {
        var input = new VerifyOtpInput
        {
            Email = "user@vietfilm.vn",
            Otp = "123456"
        };
        var errors = ValidateModel(input);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("1234567")]
    public void VerifyOtpInput_InvalidOtpLength_FailsValidation(string invalidOtp)
    {
        var input = new VerifyOtpInput
        {
            Email = "user@vietfilm.vn",
            Otp = invalidOtp
        };
        var errors = ValidateModel(input);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(VerifyOtpInput.Otp)));
    }

    [Fact]
    public void ResetPasswordInput_Valid_PassesValidation()
    {
        var input = new ResetPasswordInput
        {
            Token = "secure-reset-token-abc123xyz",
            Email = "user@vietfilm.vn",
            NewPassword = "NewPassword@456",
            ConfirmPassword = "NewPassword@456"
        };
        var errors = ValidateModel(input);
        Assert.Empty(errors);
    }

    [Fact]
    public void ResetPasswordInput_MissingToken_FailsValidation()
    {
        var input = new ResetPasswordInput
        {
            Token = "",
            Email = "user@vietfilm.vn",
            NewPassword = "NewPassword@456",
            ConfirmPassword = "NewPassword@456"
        };
        var errors = ValidateModel(input);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(ResetPasswordInput.Token)));
    }

    [Fact]
    public void ResetPasswordInput_MismatchedConfirm_FailsValidation()
    {
        var input = new ResetPasswordInput
        {
            Token = "secure-reset-token-abc123xyz",
            Email = "user@vietfilm.vn",
            NewPassword = "NewPassword@456",
            ConfirmPassword = "DifferentPassword"
        };
        var errors = ValidateModel(input);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(ResetPasswordInput.ConfirmPassword)));
    }

    [Fact]
    public void VerifyRegisterOtpInput_Valid_PassesValidation()
    {
        var input = new VerifyRegisterOtpInput
        {
            Email = "newuser@vietfilm.vn",
            Otp = "654321"
        };
        var errors = ValidateModel(input);
        Assert.Empty(errors);
    }

    [Fact]
    public void VerifyRegisterOtpInput_InvalidEmail_FailsValidation()
    {
        var input = new VerifyRegisterOtpInput
        {
            Email = "invalid-email",
            Otp = "654321"
        };
        var errors = ValidateModel(input);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(VerifyRegisterOtpInput.Email)));
    }

    [Theory]
    [InlineData("123")]
    [InlineData("1234567")]
    public void VerifyRegisterOtpInput_InvalidOtpLength_FailsValidation(string invalidOtp)
    {
        var input = new VerifyRegisterOtpInput
        {
            Email = "newuser@vietfilm.vn",
            Otp = invalidOtp
        };
        var errors = ValidateModel(input);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(VerifyRegisterOtpInput.Otp)));
    }
}
