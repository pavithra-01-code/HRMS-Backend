using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Ems;

public sealed class EmsAgentIngestService(
    HrmsDbContext db,
    IEmsDeviceCredentialService credentials,
    EmsScreenshotFileStore screenshots) : IEmsAgentIngestService
{

    public async Task<object> CheckRemapAsync(
        string empCode,
        string primaryMac,
        EmsEnrollmentTicket? ticket,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(empCode))
            throw new EmsAgentIngestException(400, "EmpCode required.");

        empCode = empCode.Trim();
        if (ticket is not null && !EmpCodeMatchesTicket(ticket, empCode))
            throw new EmsAgentIngestException(400, "EmpCode does not match enrollment ticket.");

        var employee = await ResolveEmployeeAsync(ticket, empCode, cancellationToken);
        if (employee is null)
            return new { requiresRemap = false, oldDevices = Array.Empty<object>() };

        var primary = NormalizeMac(primaryMac);
        var oldDevices = await db.EmsDevices.IgnoreQueryFilters()
            .Where(d => d.CompanyId == employee.CompanyId
                && d.EmployeeId == employee.Id
                && d.IsActive
                && !d.IsDeleted
                && d.IsAuthorized
                && d.MacAddress != primary)
            .Select(d => new
            {
                deviceId = EmsAgentProfileHelper.ToAgentDeviceId(d.Id),
                machineName = d.MachineName,
                macAddress = d.MacAddress,
                lastHeartbeatUtc = d.LastHeartbeatUtc,
            })
            .ToListAsync(cancellationToken);

        return new { requiresRemap = oldDevices.Count > 0, oldDevices };
    }

    public async Task<object> EnrollAsync(
        EmsAgentEnrollRequest request,
        EmsEnrollmentTicket? ticket,
        string clientIp,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.EmpCode))
            throw new EmsAgentIngestException(400, "FullName and EmpCode are required.");
        if (request.MacAddresses is null || request.MacAddresses.Count == 0)
            throw new EmsAgentIngestException(400, "At least one MAC address is required.");

        var macs = request.MacAddresses
            .Select(NormalizeMac)
            .Where(m => !string.IsNullOrWhiteSpace(m) && m != "00-00-00-00-00-00")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (macs.Count == 0)
            throw new EmsAgentIngestException(400, "Valid MAC addresses required.");

        var primaryMac = macs[0];
        var empCode = request.EmpCode.Trim();
        if (ticket is not null && !EmpCodeMatchesTicket(ticket, empCode))
            throw new EmsAgentIngestException(400, "EmpCode does not match enrollment ticket.");

        // Single-system rule: never create HRMS employees from the agent.
        var employee = await ResolveEmployeeAsync(ticket, empCode, cancellationToken)
            ?? throw new EmsAgentIngestException(400, "Employee code is not registered in HRMS for this company.");

        if (ticket is not null && ticket.EmployeeId != employee.Id)
            throw new EmsAgentIngestException(400, "Enrollment ticket does not match the HRMS employee.");

        var existingOther = await db.EmsDevices.IgnoreQueryFilters()
            .Where(d => d.CompanyId == employee.CompanyId
                && d.EmployeeId == employee.Id
                && d.IsActive
                && !d.IsDeleted
                && d.MacAddress != primaryMac)
            .ToListAsync(cancellationToken);

        if (existingOther.Count > 0 && !request.ConfirmRemap)
        {
            return new
            {
                status = "REMAP_REQUIRED",
                requiresRemap = true,
                message = "This employee already has another laptop mapped. Confirm transfer to map records to this device.",
                oldDevices = existingOther.Select(d => new
                {
                    deviceId = EmsAgentProfileHelper.ToAgentDeviceId(d.Id),
                    machineName = d.MachineName,
                    macAddress = d.MacAddress,
                    lastHeartbeatUtc = d.LastHeartbeatUtc,
                }),
            };
        }

        if (request.ConfirmRemap && existingOther.Count > 0)
        {
            foreach (var old in existingOther)
            {
                old.IsActive = false;
                old.IsPrimary = false;
            }
        }

        var policy = await EnsurePolicyAsync(employee.CompanyId, cancellationToken);
        var apiKey = credentials.GenerateApiKey();
        var profile = EmsAgentProfileHelper.ResolveCaptureProfile(employee.EmployeeCode);
        var blur = EmsAgentProfileHelper.IsServerEmpCode(employee.EmployeeCode)
            ? false
            : (policy.BlurScreenshots && request.BlurScreenshots);

        var machineName = Clip(request.MachineName, 100) ?? "";
        var device = await db.EmsDevices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.CompanyId == employee.CompanyId
                && d.MacAddress == primaryMac
                && !d.IsDeleted, cancellationToken);

        // Unique index UX_ems_Device_Machine is (CompanyId, EmployeeId, MachineName) — reuse soft-deleted / MAC-changed rows.
        device ??= await db.EmsDevices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.CompanyId == employee.CompanyId
                && d.EmployeeId == employee.Id
                && d.MachineName == machineName, cancellationToken);

        if (device is null)
        {
            device = new EmsDevice
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                EmployeeId = employee.Id,
                MachineName = machineName,
                OsVersion = Clip(request.OsVersion, 100),
                AgentVersion = string.IsNullOrWhiteSpace(request.AgentVersion) ? "2.1.0" : Clip(request.AgentVersion, 40),
                LocalIp = Clip(request.LocalIpAddress ?? clientIp, 45),
                PublicIp = Clip(clientIp, 45),
                MacAddress = primaryMac,
                ApiKeyHash = credentials.HashApiKey(apiKey),
                ApiKeyPrefix = credentials.GetPrefix(apiKey),
                BlurScreenshots = blur,
                CaptureProfile = profile,
                AllMacAddressesJson = JsonSerializer.Serialize(macs),
                IsAuthorized = true,
                IsActive = true,
                IsPrimary = true,
                FirstRegisteredUtc = DateTime.UtcNow,
                LastHeartbeatUtc = DateTime.UtcNow,
                CreatedDate = DateTime.UtcNow,
            };
            db.EmsDevices.Add(device);
        }
        else
        {
            device.EmployeeId = employee.Id;
            device.MachineName = Clip(request.MachineName, 100) ?? device.MachineName;
            device.OsVersion = Clip(request.OsVersion, 100) ?? device.OsVersion;
            device.AgentVersion = string.IsNullOrWhiteSpace(request.AgentVersion)
                ? device.AgentVersion
                : Clip(request.AgentVersion, 40);
            device.LocalIp = Clip(request.LocalIpAddress ?? clientIp, 45);
            device.PublicIp = Clip(clientIp, 45);
            device.ApiKeyHash = credentials.HashApiKey(apiKey);
            device.ApiKeyPrefix = credentials.GetPrefix(apiKey);
            device.BlurScreenshots = blur;
            device.CaptureProfile = profile;
            device.AllMacAddressesJson = JsonSerializer.Serialize(macs);
            device.IsAuthorized = true;
            device.IsActive = true;
            device.IsPrimary = true;
            device.IsDeleted = false;
            device.LastHeartbeatUtc = DateTime.UtcNow;
            device.FirstRegisteredUtc ??= DateTime.UtcNow;
        }

        if (request.ConfirmRemap)
        {
            foreach (var old in existingOther)
                old.ReplacedByDeviceId = null; // set after save
        }

        await db.SaveChangesAsync(cancellationToken);

        if (request.ConfirmRemap && existingOther.Count > 0)
        {
            foreach (var old in existingOther)
                old.ReplacedByDeviceId = device.Id;
            await db.SaveChangesAsync(cancellationToken);
        }

        if (ticket is not null)
        {
            ticket.UsedAtUtc = DateTime.UtcNow;
            ticket.UsedByDeviceId = device.Id;
            await db.SaveChangesAsync(cancellationToken);
        }

        var fullName = $"{employee.FirstName} {employee.LastName}".Trim();
        if (string.IsNullOrWhiteSpace(fullName))
            fullName = request.FullName.Trim();
        return new
        {
            status = "SUCCESS",
            deviceId = EmsAgentProfileHelper.ToAgentDeviceId(device.Id),
            apiKey,
            apiKeyRotated = true,
            requiresRemap = false,
            detectedPublicIp = clientIp,
            assignedEmployee = new
            {
                employeeId = employee.Id,
                fullName,
                empCode = employee.EmployeeCode,
                location = ticket?.Location ?? request.Location,
            },
            config = EmsAgentProfileHelper.BuildConfig(device, policy, employee.EmployeeCode),
        };
    }

    public async Task<object?> HeartbeatAsync(
        long deviceId,
        string? localIp,
        string? agentVersion,
        string? sessionState,
        string clientIp,
        CancellationToken cancellationToken)
    {
        var device = await db.EmsDevices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.Id == deviceId && !d.IsDeleted && d.IsActive, cancellationToken);
        if (device is null)
            return null;

        device.LastHeartbeatUtc = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(localIp))
            device.LocalIp = Clip(localIp, 45);
        device.PublicIp = Clip(clientIp, 45);
        if (!string.IsNullOrWhiteSpace(agentVersion))
            device.AgentVersion = Clip(agentVersion, 40);

        var employee = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == device.EmployeeId && !e.IsDeleted, cancellationToken);
        if (employee is not null)
        {
            device.CaptureProfile = EmsAgentProfileHelper.ResolveCaptureProfile(employee.EmployeeCode);
            if (EmsAgentProfileHelper.IsServerEmpCode(employee.EmployeeCode))
                device.BlurScreenshots = false;
        }

        await db.SaveChangesAsync(cancellationToken);
        var policy = await EnsurePolicyAsync(device.CompanyId, cancellationToken);

        return new
        {
            ok = true,
            serverUtc = DateTime.UtcNow,
            config = EmsAgentProfileHelper.BuildConfig(device, policy, employee?.EmployeeCode),
            pendingNotifications = Array.Empty<object>(),
            sessionState,
        };
    }

    public async Task<object> PushActivityAsync(
        long authDeviceId,
        EmsAgentActivityRequest dto,
        string clientIp,
        CancellationToken cancellationToken)
    {
        // Agent HTTP disconnects cancel RequestAborted and freeze VS on TaskCanceledException.
        // Finish the write with an independent token; ClientRecordId makes retries idempotent.
        _ = cancellationToken;
        var dbToken = CancellationToken.None;

        if (authDeviceId != dto.DeviceId)
            throw new EmsAgentIngestException(403, "Device id mismatch.");

        EmsDevice device;
        try
        {
            device = await db.EmsDevices.IgnoreQueryFilters()
                .FirstOrDefaultAsync(d => d.Id == authDeviceId && !d.IsDeleted && d.IsActive, dbToken)
                ?? throw new EmsAgentIngestException(404, "Device not linked to employee.");
        }
        catch (Exception ex) when (ex is TimeoutException || IsSqlTimeout(ex))
        {
            throw new EmsAgentIngestException(503, "Database timed out while ingesting activity.");
        }

        var clientRecordId = Clip(dto.ClientRecordId, 64);
        if (!string.IsNullOrEmpty(clientRecordId))
        {
            var exists = await db.EmsActivityMetrics.IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(a => a.ClientRecordId == clientRecordId && !a.IsDeleted, dbToken);
            if (exists)
                return new { received = true, duplicate = true };
        }

        var domain = ExtractDomain(dto.BrowserUrl);
        var category = Classify(dto.ForegroundProcess, domain);
        db.EmsActivityMetrics.Add(new EmsActivityMetric
        {
            CompanyId = device.CompanyId,
            EmployeeId = device.EmployeeId,
            DeviceId = device.Id,
            TimestampUtc = dto.TimestampUtc.ToUniversalTime(),
            LocalIp = Clip(dto.LocalIpAddress ?? device.LocalIp, 45),
            PublicIp = Clip(clientIp, 45),
            SessionState = string.IsNullOrWhiteSpace(dto.SessionState) ? "ACTIVE_UNLOCKED" : Clip(dto.SessionState, 40)!,
            MachineActiveSeconds = Math.Min((byte)60, dto.MachineActiveSeconds),
            UserActiveSeconds = Math.Min((byte)60, dto.UserActiveSeconds),
            AppName = Clip(dto.ForegroundProcess, 150),
            WindowTitle = Clip(dto.WindowTitle, 500),
            BrowserName = Clip(dto.BrowserName, 50),
            RawUrl = Clip(dto.BrowserUrl, 2048),
            Domain = Clip(domain, 255),
            Category = category,
            IsOfflineBuffered = dto.IsOfflineBuffered,
            ClientRecordId = clientRecordId,
            MouseEventDeltas = Math.Max(0, dto.MouseEventDeltas),
            KeyboardEventCount = Math.Max(0, dto.KeyboardEventCount),
            ProductivityWeight = category switch
            {
                "Productive" => 1.00m,
                "Unproductive" => 0.00m,
                _ => 0.50m,
            },
        });

        // Also keep legacy minute table warm for existing HRMS EMS board.
        db.EmsActivityMinutes.Add(new EmsActivityMinute
        {
            CompanyId = device.CompanyId,
            EmployeeId = device.EmployeeId,
            DeviceId = device.Id,
            TimestampUtc = dto.TimestampUtc.ToUniversalTime(),
            UserActiveSeconds = Math.Min(60, (int)dto.UserActiveSeconds),
            MachineActiveSeconds = Math.Min(60, (int)dto.MachineActiveSeconds),
            AppName = Clip(dto.ForegroundProcess, 150),
            Domain = Clip(domain, 255),
            WindowTitle = Clip(dto.WindowTitle, 300),
            Category = category,
        });

        device.LastHeartbeatUtc = DateTime.UtcNow;
        try
        {
            await db.SaveChangesAsync(dbToken);
        }
        catch (DbUpdateException) when (!string.IsNullOrEmpty(clientRecordId))
        {
            // Concurrent / offline replay of the same ClientRecordId — idempotent success.
            db.ChangeTracker.Clear();
            return new { received = true, duplicate = true };
        }
        catch (Exception ex) when (ex is TimeoutException || IsSqlTimeout(ex))
        {
            throw new EmsAgentIngestException(503, "Database timed out while ingesting activity.");
        }
        return new { received = true };
    }

    static bool IsSqlTimeout(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is Microsoft.Data.SqlClient.SqlException sql
                && (sql.Number == -2 || sql.Message.Contains("Execution Timeout Expired", StringComparison.OrdinalIgnoreCase)))
                return true;
            if (current is TimeoutException)
                return true;
        }
        return false;
    }

    public async Task<object> PushActivityBatchAsync(
        long authDeviceId,
        IReadOnlyList<EmsAgentActivityRequest> items,
        string clientIp,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var count = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items.Take(100))
        {
            if (item.DeviceId != authDeviceId)
                throw new EmsAgentIngestException(403, "Device id mismatch.");

            var clientRecordId = Clip(item.ClientRecordId, 64);
            if (!string.IsNullOrEmpty(clientRecordId) && !seen.Add(clientRecordId))
                continue;

            await PushActivityAsync(authDeviceId, item with { IsOfflineBuffered = true }, clientIp, CancellationToken.None);
            count++;
        }

        return new { receivedCount = count };
    }

    public async Task<object> SaveScreenshotJsonAsync(
        long authDeviceId,
        EmsAgentScreenshotJsonRequest request,
        CancellationToken cancellationToken)
    {
        if (authDeviceId != request.DeviceId)
            throw new EmsAgentIngestException(403, "Device id mismatch.");

        var device = await db.EmsDevices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.Id == authDeviceId && !d.IsDeleted && d.IsActive, cancellationToken)
            ?? throw new EmsAgentIngestException(404, "Device not found.");

        if (!string.IsNullOrEmpty(request.ClientRecordId))
        {
            var existing = await db.EmsScreenshots.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.ClientRecordId == request.ClientRecordId && !s.IsDeleted, cancellationToken);
            if (existing is not null)
                return new { screenshotId = existing.PublicId, saved = true, duplicate = true };
        }

        if (string.IsNullOrWhiteSpace(request.ImageBase64))
            throw new EmsAgentIngestException(400, "imageBase64 is required.");

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(request.ImageBase64);
        }
        catch
        {
            throw new EmsAgentIngestException(400, "imageBase64 is invalid.");
        }

        if (bytes.Length == 0 || bytes.Length > EmsScreenshotFileStore.MaxBytes)
            throw new EmsAgentIngestException(400, "Screenshot must be under 2 MB.");

        var employee = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == device.EmployeeId, cancellationToken);
        var blur = request.BlurApplied;
        if (employee is not null && EmsAgentProfileHelper.IsServerEmpCode(employee.EmployeeCode))
            blur = false;

        var captured = request.CapturedAtUtc.ToUniversalTime();
        var publicId = Guid.NewGuid();
        var relative = $"{device.CompanyId}/{device.EmployeeId}/{captured:yyyy}/{captured:MM}/{captured:dd}/{captured:HH}/{publicId:N}.jpg";
        await screenshots.SaveAsync(relative, bytes, cancellationToken);

        var policy = await EnsurePolicyAsync(device.CompanyId, cancellationToken);
        var row = new EmsScreenshot
        {
            PublicId = publicId,
            CompanyId = device.CompanyId,
            EmployeeId = device.EmployeeId,
            DeviceId = device.Id,
            CapturedAtUtc = captured,
            RelativePath = relative,
            Blurred = blur,
            FileSizeBytes = bytes.Length,
            ResolutionWidth = request.ResolutionWidth,
            ResolutionHeight = request.ResolutionHeight,
            ClientRecordId = Clip(request.ClientRecordId, 64),
            IsOfflineBuffered = request.IsOfflineBuffered,
            CaptureIntervalSeconds = (short)Math.Clamp(policy.ScreenshotIntervalSeconds, 30, 900),
        };
        db.EmsScreenshots.Add(row);
        device.LastHeartbeatUtc = DateTime.UtcNow;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (!string.IsNullOrEmpty(request.ClientRecordId))
        {
            // Concurrent / offline replay of the same ClientRecordId — treat as success.
            var existing = await db.EmsScreenshots.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.ClientRecordId == request.ClientRecordId, cancellationToken);
            if (existing is not null)
                return new { screenshotId = existing.PublicId, saved = true, duplicate = true };
            throw;
        }

        return new { screenshotId = publicId, saved = true };
    }

    public async Task<(string PlainTicket, DateTime ExpiresAtUtc)> MintLocalTicketAsync(
        long companyId,
        long employeeId,
        string employeeCode,
        string fullName,
        string? department,
        string? designation,
        string? location,
        int ttlMinutes,
        long? createdByUserId,
        CancellationToken cancellationToken)
    {
        var plain = EmsEnrollmentTicketHelper.GeneratePlainTicket();
        var expires = DateTime.UtcNow.AddMinutes(Math.Clamp(ttlMinutes, 1, 1440));
        db.EmsEnrollmentTickets.Add(new EmsEnrollmentTicket
        {
            TicketId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = employeeId,
            EmployeeCode = employeeCode.Trim(),
            FullName = fullName.Trim(),
            Department = department,
            Designation = designation,
            Location = location,
            TokenHash = EmsEnrollmentTicketHelper.HashTicketSecret(plain),
            TokenPrefix = EmsEnrollmentTicketHelper.GetTokenPrefix(plain),
            ExpiresAtUtc = expires,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = createdByUserId,
        });
        await db.SaveChangesAsync(cancellationToken);
        return (plain, expires);
    }

    async Task<Employee?> ResolveEmployeeAsync(EmsEnrollmentTicket? ticket, string empCode, CancellationToken cancellationToken)
    {
        if (ticket is not null)
        {
            return await db.Employees.IgnoreQueryFilters()
                .FirstOrDefaultAsync(e => e.Id == ticket.EmployeeId
                    && e.CompanyId == ticket.CompanyId
                    && !e.IsDeleted
                    && e.IsActive, cancellationToken);
        }

        // Legacy token path: ambiguous across companies — prefer unique active match.
        var matches = await db.Employees.IgnoreQueryFilters()
            .Where(e => e.EmployeeCode == empCode && !e.IsDeleted && e.IsActive)
            .Take(2)
            .ToListAsync(cancellationToken);
        return matches.Count == 1 ? matches[0] : null;
    }

    async Task<EmsPolicy> EnsurePolicyAsync(long companyId, CancellationToken cancellationToken)
    {
        var policy = await db.EmsPolicies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.CompanyId == companyId && !p.IsDeleted, cancellationToken);
        if (policy is not null)
            return policy;

        policy = new EmsPolicy
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Enabled = true,
            SelfView = true,
            BlurScreenshots = true,
            RetentionDays = 30,
            IdleThresholdSeconds = 300,
            ScreenshotIntervalSeconds = 300,
            ScreenshotsPerInterval = 5,
            WorkdayStartMinutes = 540,
            WorkdayEndMinutes = 1080,
            EnrollmentKey = Guid.NewGuid().ToString("N"),
            CreatedDate = DateTime.UtcNow,
        };
        db.EmsPolicies.Add(policy);
        await db.SaveChangesAsync(cancellationToken);
        return policy;
    }

    static bool EmpCodeMatchesTicket(EmsEnrollmentTicket ticket, string empCode) =>
        string.Equals(ticket.EmployeeCode.Trim(), empCode.Trim(), StringComparison.OrdinalIgnoreCase);

    static string NormalizeMac(string? mac)
    {
        if (string.IsNullOrWhiteSpace(mac)) return "";
        var hex = new string(mac.Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant();
        if (hex.Length != 12) return mac.Trim().ToUpperInvariant();
        return string.Join('-', Enumerable.Range(0, 6).Select(i => hex.Substring(i * 2, 2)));
    }

    static string? ExtractDomain(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return Clip(url, 255);
        return uri.Host;
    }

    static string Classify(string? app, string? domain)
    {
        var hay = $"{app} {domain}".ToLowerInvariant();
        if (hay.Contains("visual studio") || hay.Contains("code") || hay.Contains("excel")
            || hay.Contains("outlook") || hay.Contains("teams") || hay.Contains("word"))
            return "Productive";
        if (hay.Contains("youtube") || hay.Contains("netflix") || hay.Contains("facebook")
            || hay.Contains("instagram") || hay.Contains("game"))
            return "Unproductive";
        return "Neutral";
    }

    static string? Clip(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}

public sealed class EmsAgentIngestException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
