namespace EyemekpazariCore.Models
{
    public class OtpRequest
    {
        public string? PhoneNumber { get; set; }
    }

    public class OtpVerifyRequest
    {
        public string? Code { get; set; }
    }

    public class EmailOtpRequest
    {
        public string? Email { get; set; }
    }

    public class EmailOtpVerifyRequest
    {
        public string? Code { get; set; }
    }
}