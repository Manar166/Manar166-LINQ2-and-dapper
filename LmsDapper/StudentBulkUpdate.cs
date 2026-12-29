using System;
using System.Collections.Generic;
using System.Text;

namespace LmsDapper
{
    public class StudentBulkUpdate
    {
        public string StudentNumber { get; set; } = "";

        public decimal? CurrentGpa { get; set; }

        public string? EmergencyContactPhone { get; set; }
    }
}
