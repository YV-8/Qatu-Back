using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Bussiness.Validators;

public static class SellerRequestValidator
{
    public static IReadOnlyCollection<(SocialNetworkName Name, string Url)> Validate(
        string? title,
        string? phoneNumber,
        string? description,
        IReadOnlyCollection<SellerSocialNetworkDto>? socialNetworks)
    {
        var errors = new List<ValidationErrorDetailDto>();

        if (string.IsNullOrWhiteSpace(title))
            errors.Add(new("title", "Title is required."));
        else if (title.Trim().Length > 100)
            errors.Add(new("title", "Title cannot exceed 100 characters."));

        if (string.IsNullOrWhiteSpace(phoneNumber))
            errors.Add(new("phoneNumber", "Phone number is required."));
        else if (phoneNumber.Trim().Length > 30)
            errors.Add(new("phoneNumber", "Phone number cannot exceed 30 characters."));

        if (string.IsNullOrWhiteSpace(description))
            errors.Add(new("description", "Description is required."));
        else if (description.Trim().Length > 1000)
            errors.Add(new("description", "Description cannot exceed 1000 characters."));

        var networks = new List<(SocialNetworkName Name, string Url)>();
        foreach (var submittedNetwork in socialNetworks ?? [])
        {
            if (!Enum.TryParse<SocialNetworkName>(
                    submittedNetwork.Name,
                    ignoreCase: true,
                    out var name)
                || !Enum.IsDefined(name))
            {
                errors.Add(new(
                    "socialNetworks.name",
                    "Name must be Facebook, Instagram, TikTok or X."));
                continue;
            }

            var url = submittedNetwork.Url?.Trim();
            if (string.IsNullOrWhiteSpace(url)
                || url.Length > 2048
                || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                errors.Add(new(
                    $"socialNetworks.{name}",
                    "A valid HTTP or HTTPS URL is required."));
                continue;
            }

            if (networks.Any(network => network.Name == name))
            {
                errors.Add(new(
                    "socialNetworks",
                    $"The {name} social network can only be added once."));
                continue;
            }

            networks.Add((name, url));
        }

        if (errors.Count > 0)
            throw new InvalidSellerRequestException(errors);

        return networks;
    }
}
