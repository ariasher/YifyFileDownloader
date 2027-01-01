using YifyApi.Models.Transit.Response.Contracts;
using System.Text.Json.Serialization;

namespace YifyApi.Models.Transit.Response
{
    public class ResponseDTO: IResponseDTO
    {
        public required string Status { get; set; }
        public required string Message { get; set; }
        public object? Data { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PaginationDTO? Pagination { get; set; }
    }
}
