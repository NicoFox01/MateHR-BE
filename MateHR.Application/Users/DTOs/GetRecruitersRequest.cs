namespace MateHR.Application.Users.DTOs
{
    public class GetRecruitersRequest
    {
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? Search { get; set; }
        public bool IncludeInactive { get; set; } = false;
    }
}
