namespace HarishERP.Application.DTOs;

public record BusinessProfileDto(
    Guid Id,
    string BusinessName,
    string Address,
    string City,
    string Pin,
    string State,
    string Country,
    string Gstin,
    string Pan,
    string Email,
    string Phone,
    string BankName,
    string AccountNumber,
    string Ifsc,
    string UpiId,
    string Logo,
    string Signature);

public record SaveBusinessProfileRequest(
    string? BusinessName = null,
    string? Address = null,
    string? City = null,
    string? Pin = null,
    string? State = null,
    string? Country = null,
    string? Gstin = null,
    string? Pan = null,
    string? Email = null,
    string? Phone = null,
    string? BankName = null,
    string? AccountNumber = null,
    string? Ifsc = null,
    string? UpiId = null,
    string? Logo = null,
    string? Signature = null);