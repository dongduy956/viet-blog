using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Auth.Application.Interfaces;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Contracts.Protos.Auth;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;

namespace Auth.Application.Services;

public partial class SettingService(IAuthUnitOfWork unitOfWork, IGoogleTokenVerifier google) : ISettingService
{
    private static readonly HashSet<string> SupportedTypes =
        ["string", "number", "boolean", "json"];

    public async Task<ServiceResult<SettingCatalog>> ListAsync(
        SettingParams request,
        CancellationToken cancellationToken = default)
    {
        var response = new SettingCatalog();
        response.Settings.AddRange(await ToMessagesAsync(await GetAllAsync(cancellationToken), cancellationToken));
        return ServiceResult<SettingCatalog>.Success(response);
    }

    public async Task<ServiceResult<SettingCatalog>> ListPublicAsync(
        SettingParams request,
        CancellationToken cancellationToken = default)
    {
        var response = new SettingCatalog();
        response.Settings.AddRange((await GetAllAsync(cancellationToken))
            .Where(setting => setting.IsPublic)
            .Select(ToPublicMessage));
        // From the configuration of the server, not from the settings page. The client shows the button only if it is there.
        if (google.ClientId.Length > 0)
            response.Settings.Add(new SettingMessage
            {
                Key = "auth.google_client_id", Value = google.ClientId, ValueType = "string", IsPublic = true
            });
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
            if (SettingDefinition.All.TryGetValue(normalized.Key, out var definition))
            {
                normalized.Value = SettingDefinition.Normalize(item.Value, definition.ValueType);
                normalized.ValueType = definition.ValueType;
                normalized.Description = definition.Description;
                normalized.IsPublic = true;
            }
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
        response.Settings.AddRange(await ToMessagesAsync(updated.OrderBy(setting => setting.Key), cancellationToken));
        return ServiceResult<UpdateSettingResult>.Success(response);
    }

    // Settings the application uses are listed even before anyone has saved them.
    private async Task<List<SettingEntity>> GetAllAsync(CancellationToken cancellationToken)
    {
        var settings = await unitOfWork.Settings.GetAllAsync(cancellationToken);
        var missing = new Dictionary<string, SettingDefinition>(SettingDefinition.All);
        foreach (var setting in settings)
        {
            if (!missing.Remove(setting.Key, out var definition)) continue;
            setting.ValueType = definition.ValueType;
            setting.Description = definition.Description;
            setting.IsPublic = true;
        }
        settings.AddRange(missing.Values.Select(definition => new SettingEntity
        {
            Key = definition.Key,
            Value = definition.DefaultValue,
            ValueType = definition.ValueType,
            Description = definition.Description,
            IsPublic = true
        }));
        return [.. settings.OrderBy(setting => setting.Key, StringComparer.Ordinal)];
    }

    private async Task<List<SettingMessage>> ToMessagesAsync(
        IEnumerable<SettingEntity> settings, CancellationToken cancellationToken)
    {
        var messages = settings.Select(ToMessage).ToList();
        var userIds = messages.Select(message => message.UpdatedBy).Where(id => id > 0).Distinct().ToArray();
        if (userIds.Length == 0) return messages;
        var names = await unitOfWork.Users.Query().AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.DisplayName, cancellationToken);
        foreach (var message in messages)
            message.UpdatedByName = names.GetValueOrDefault(message.UpdatedBy, string.Empty);
        return messages;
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

        if (SettingDefinition.All.TryGetValue(key, out var definition))
            return definition.Check(value) is { } problem
                ? ServiceError.Validation($"Setting '{key}' {problem}", key, "invalid_setting_value")
                : null;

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
        UpdatedAt = setting.UpdatedAt == default ? string.Empty : setting.UpdatedAt.ToString("O"),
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
