using Access.Domain;
using Access.Domain.Users;
using Access.Domain.Users.ValueObjects;

namespace Access.Domain.Tests;

public class EmailTests
{
    [Theory]
    [InlineData("mette@example.com", "mette@example.com")]
    [InlineData("  Mette.Hansen@Example.COM  ", "mette.hansen@example.com")]
    [InlineData("a+tag@sub.example.dk", "a+tag@sub.example.dk")]
    public void Valid_addresses_are_trimmed_and_lower_cased(string input, string expected) =>
        Assert.Equal(expected, Email.Create(input).Value);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-at-sign")]
    [InlineData("@example.com")]
    [InlineData("mette@")]
    [InlineData("a@@example.com")]
    [InlineData("a@b@example.com")]
    [InlineData("mette@example")]
    [InlineData("mette@.example.com")]
    [InlineData("mette@example.com.")]
    [InlineData("mette@exa..mple.com")]
    [InlineData("me tte@example.com")]
    public void Invalid_addresses_are_rejected_with_a_code(string? input) =>
        Assert.Equal("access.email.invalid", Assert.Throws<AccessException>(() => Email.Create(input)).Code);

    [Fact]
    public void An_address_over_256_characters_is_rejected_and_reports_the_limit()
    {
        var tooLong = new string('a', 250) + "@example.com";

        var e = Assert.Throws<AccessException>(() => Email.Create(tooLong));

        Assert.Equal("access.email.too-long", e.Code);
        Assert.Equal(Email.MaxLength, e.Parameters["max"]);
    }

    [Fact]
    public void Addresses_that_differ_only_in_case_are_equal()
    {
        Assert.Equal(Email.Create("A@Example.com"), Email.Create("a@example.COM"));
    }
}

public class PasswordPolicyTests
{
    [Fact]
    public void Ten_characters_is_enough_and_there_are_no_composition_rules() =>
        PasswordPolicy.Validate("aaaaaaaaaa");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123456789")]
    public void Too_short_passwords_report_the_minimum(string? password)
    {
        var e = Assert.Throws<AccessException>(() => PasswordPolicy.Validate(password));

        Assert.Equal("access.password.too-short", e.Code);
        Assert.Equal(PasswordPolicy.MinLength, e.Parameters["min"]);
    }

    [Fact]
    public void Passwords_longer_than_the_maximum_are_rejected()
    {
        var e = Assert.Throws<AccessException>(() => PasswordPolicy.Validate(new string('x', PasswordPolicy.MaxLength + 1)));

        Assert.Equal("access.password.too-long", e.Code);
        PasswordPolicy.Validate(new string('x', PasswordPolicy.MaxLength)); // the limit itself is fine
    }

    [Fact]
    public void Spaces_and_unicode_are_allowed_so_passphrases_work() =>
        PasswordPolicy.Validate("en lang sætning med æøå");
}

public class UserTests
{
    private static readonly Email Mette = Email.Create("mette@example.com");

    [Fact]
    public void Register_trims_the_name_and_starts_as_an_ordinary_user()
    {
        var user = User.Register(Mette, "  Mette Hansen  ", "hash");

        Assert.NotEqual(Guid.Empty, user.Id.Value);
        Assert.Equal("Mette Hansen", user.DisplayName);
        Assert.Equal(Mette, user.Email);
        Assert.Equal("hash", user.PasswordHash);
        Assert.False(user.IsPlatformAdmin);
    }

    [Fact]
    public void Every_registration_gets_its_own_id() =>
        Assert.NotEqual(User.Register(Mette, "A", "h").Id, User.Register(Mette, "A", "h").Id);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_display_name_is_required(string? name) =>
        Assert.Equal("access.displayName.required", Assert.Throws<AccessException>(() => User.Register(Mette, name, "h")).Code);

    [Fact]
    public void A_display_name_over_the_limit_is_rejected_and_reports_it()
    {
        var e = Assert.Throws<AccessException>(() => User.Register(Mette, new string('n', User.MaxDisplayNameLength + 1), "h"));

        Assert.Equal("access.displayName.too-long", e.Code);
        Assert.Equal(User.MaxDisplayNameLength, e.Parameters["max"]);
        User.Register(Mette, new string('n', User.MaxDisplayNameLength), "h"); // exactly the limit is fine
    }

    [Fact]
    public void Platform_admin_can_be_granted_and_revoked()
    {
        var user = User.Register(Mette, "Mette", "h");

        user.GrantPlatformAdmin();
        Assert.True(user.IsPlatformAdmin);

        user.RevokePlatformAdmin();
        Assert.False(user.IsPlatformAdmin);
    }

    [Fact]
    public void ChangePassword_replaces_the_hash()
    {
        var user = User.Register(Mette, "Mette", "old");

        user.ChangePassword("new");

        Assert.Equal("new", user.PasswordHash);
    }
}
