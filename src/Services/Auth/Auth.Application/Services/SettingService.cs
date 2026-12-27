using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Auth.Application.Interfaces;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Contracts.Protos.Auth;
using Contracts.Results;

namespace Auth.Application.Services;

public partial class SettingService(IAuthUnitOfWork unitOfWork) : ISettingService
{
    private static readonly HashSet<string> SupportedTypes =
        ["string", "number", "boolean", "json"];

    public async Task<ServiceResult<SettingCatalog>> ListAsync(
        SettingParams request,
        CancellationToken cancellationToken = default)
    {
        var response = new SettingCatalog();
        response.Settings.AddRange((await unitOfWork.Settings.GetAllAsync(cancellationToken)).Select(ToMessage));
        return ServiceResult<SettingCatalog>.Success(response);
    }

    public async Task<ServiceResult<SettingCatalog>> ListPublicAsync(
        SettingParams request,
        CancellationToken cancellationToken = default)
    {
        var response = new SettingCatalog();
        response.Settings.AddRange((await unitOfWork.Settings.GetPublicAsync(cancellationToken)).Select(ToPublicMessage));
        return ServiceResult<SettingCatalog>.Success(response);
    }

    public async Task<ServiceResult<UpdateSettingResult>> UpdateAsync(
        SettingUpdate request,
        long updatedBy,
        CancellationToken cancellationToken = default)
    {
        if (updatedBy <= 0)
            return ServiceResult<UpdateSettingResult>.Failure(ServiceError.Unauthorized());
        if (request.Settings.Count is 0 or > 100)
            return ServiceResult<UpdateSettingResult>.Failure(
                ServiceError.Validation("Between 1 and 100 settings are required.", "settings", "invalid_settings_count"));

        var duplicateKey = request.Settings
            .GroupBy(setting => setting.Key.Trim(), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1)?.Key;
        if (duplicateKey != null)
            return ServiceResult<UpdateSettingResult>.Failure(
                ServiceError.Validation($"Duplicate setting key: {duplicateKey}", "settings", "duplicate_setting_key"));

        var requests = request.Settings.Select(item =>
        {
            var normalized = item.Clone();
            normalized.Key = item.Key.Trim().ToLowerInvariant();
            normalized.ValueType = item.ValueType.Trim().ToLowerInvariant();
            return normalized;
        }).ToArray();
        foreach (var item in requests)
        {
            var error = Validate(item.Key, item.Value, item.ValueType, item.Description);
            if (error != null)
                return ServiceResult<UpdateSettingResult>.Failure(error);
        }

        var keys = requests.Select(item => item.Key).ToArray();
        var existing = (await unitOfWork.Settings.GetByKeysAsync(keys, cancellationToken))
            .ToDictionary(setting => setting.Key, StringComparer.Ordinal);
        var updated = new List<SettingEntity>(requests.Length);
        var now = DateTime.UtcNow;
        foreach (var item in requests)
        {
            if (!existing.TryGetValue(item.Key, out var entity))
            {
                entity = new SettingEntity { Key = item.Key };
                await unitOfWork.Settings.AddAsync(entity, cancellationToken);
            }

            entity.Value = item.Value;
            entity.ValueType = item.ValueType;
            entity.Description = string.IsNullOrWhiteSpace(item.Description)
                ? null
                : item.Description.Trim();
            entity.IsPublic = item.IsPublic;
            entity.UpdatedAt = now;
            entity.UpdatedBy = updatedBy;
            updated.Add(entity);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        var response = new UpdateSettingResult();
        response.Settings.AddRange(updated.OrderBy(setting => setting.Key).Select(ToMessage));
        return ServiceResult<UpdateSettingResult>.Success(response);
    }

    private static ServiceError? Validate(string key, string value, string valueType, string? description)
    {
        if (key.Length is 0 or > 150 || !SettingKeyRegex().IsMatch(key))
            return ServiceError.Validation(
                "Setting keys may contain lowercase letters, numbers, dots, dashes and underscores.",
                "key",
                "invalid_setting_key");
        if (!SupportedTypes.Contains(valueType))
            return ServiceError.Validation("Unsupported setting value type.", "valueType", "unsupported_setting_type");
        if (value.Length > 20_000)
            return ServiceError.Validation(
                "Setting values cannot exceed 20,000 characters.", "value", "setting_value_too_long");
        if (description?.Length > 2_000)
            return ServiceError.Validation(
                "Setting descriptions cannot exceed 2,000 characters.", "description", "setting_description_too_long");

        if (valueType == "boolean" && !bool.TryParse(value, out _))
            return ServiceError.Validation($"Setting '{key}' must be a boolean.", "value", "invalid_boolean_setting");
        if (valueType == "number" &&
            !decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
            return ServiceError.Validation($"Setting '{key}' must be a number.", "value", "invalid_number_setting");
        if (valueType == "json")
        {
            try { JsonDocument.Parse(value).Dispose(); }
            catch (JsonException)
            {
                return ServiceError.Validation(
                    $"Setting '{key}' must contain valid JSON.", "value", "invalid_json_setting");
            }
        }

        return null;
    }

    private static SettingMessage ToMessage(SettingEntity setting) => new()
    {
        Key = setting.Key,
        Value = setting.Value ?? string.Empty,
        ValueType = setting.ValueType,
        Description = setting.Description ?? string.Empty,
        IsPublic = setting.IsPublic,
        UpdatedAt = setting.UpdatedAt.ToString("O"),
        UpdatedBy = setting.UpdatedBy ?? 0
    };

    private static SettingMessage ToPublicMessage(SettingEntity setting) => new()
    {
        Key = setting.Key,
        Value = setting.Value ?? string.Empty,
        ValueType = setting.ValueType,
        Description = setting.Description ?? string.Empty,
        IsPublic = setting.IsPublic
    };

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SettingKeyRegex();
}
