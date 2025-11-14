using System;

namespace GameServerApi.Models;

public record ErrorResponse
{
    public string Message { get; init; }
    public string Code { get; init; }

    public ErrorResponse(string message, string code)
    {
        Message = message;
        Code = code;
    }
}
