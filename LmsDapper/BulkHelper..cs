using LmsDapper;
using Microsoft.Data.SqlClient;
using RepoDb;
using System.Data;

public static class BulkHelper
{
    public static void Initialize()
    {
        GlobalConfiguration
            .Setup()
            .UseSqlServer();
    }

    public static async Task<int> UpdateStudentsAsync(
        SqlConnection connection,
        List<StudentBulkUpdate> updates,
        SqlTransaction transaction)
    {
        using var table = new DataTable();

        // Define columns

        table.Columns.Add("StudentNumber", typeof(string));
        table.Columns.Add("CurrentGpa", typeof(decimal));
        table.Columns.Add("EmergencyContactPhone", typeof(string));

        // Add rows

        foreach (var student in updates)
        {
            table.Rows.Add(
                student.StudentNumber,
                (object?)student.CurrentGpa ?? DBNull.Value,
                (object?)student.EmergencyContactPhone ?? DBNull.Value);
        }

        // Bulk Update

        return await connection.BulkUpdateAsync(
            "[identity].StudentProfiles",
            table,
            qualifiers: Field.From("StudentNumber"),
            transaction: transaction);
    }
}