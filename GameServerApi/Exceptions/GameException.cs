using System;
using System.Net;

namespace GameServerApi.Exceptions
{
    public class GameException : Exception
    {
        public string Code { get; }
        public int StatusCode { get; }

        public GameException(string message, string code, int statusCode = 400)
            : base(message)
        {
            Code = code;
            StatusCode = statusCode;
        }
    }
}
