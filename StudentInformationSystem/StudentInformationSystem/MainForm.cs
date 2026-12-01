using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Forms;
using MySql.Data.MySqlClient;

namespace StudentInformationSystem
{
      /* SIMS - Student Information Management System (C#, Windows Forms)
      
       PAPER QUICK MAP, for easy access to the requirements sa documentation 
       PAPER 1.3 Main features   - Login, Student Sign Up, Dashboard counts,
                                      Student Records (Add / Edit / Delete),
                                      Pending Registrations, Manage Teachers,
                                      Teacher Sign Up (one-time invite codes)
       PAPER 2.2 Problem solving - one #region per feature (see region names)
       PAPER 3   Program flow    - Welcome - Login or Sign Up - Dashboard - pages from the menu
       PAPER 4   Program code    - MainForm.cs (back end) + MainForm.UI.cs (front end)
       PAPER 5.1 Conditionals and Loops
       PAPER 5.2 Functions (methods with parameters / return values)
       PAPER 5.3 GUI Programming (controls + Click events)
       PAPER 5.4 Classes and Collections (List<T>, LINQ)
       PAPER 6.2 Libraries: MySql.Data (NuGet package) + Windows Forms (built in)
       PAPER 7.2 MySQL database: load at startup + save after every change (region 9)
    
    Data is saved in a MySQL database (sims_db). If MySQL cannot be reached, the app still runs
    but keeps everything in memory only (it resets when the app closes). */

    // BACK END: data, accounts, rules and the MySQL database.
    // The screens (front end) are in MainForm.UI.cs. Both files make up ONE class (partial class).
    public partial class MainForm : Form
    {
        #region 1. Data and Setup  [PAPER 4 / 5.4]

        // PAPER 5.4 Collections: List keeps all accounts and student records in memory
        private readonly List<Account> accounts = new List<Account>();
        private readonly List<StudentRecord> students = new List<StudentRecord>();
        private readonly List<InviteCode> inviteCodes = new List<InviteCode>();
        private Account currentAccount;
        private bool databaseAvailable = false;   // PAPER 7.2 becomes true only if MySQL loaded successfully

        // administrator details
        private const string InitialAdminUsername = "admin";
        private const string InitialAdminPassword = "Admin@123";

        // MySQL connection string. password should be the same as sa mysql data base
        // The database name (sims_db) matches the one created by sims_database.sql
        private const string MySqlConnectionString =
            "server=localhost;user id=root;password=Zach1012;database=sims_db;";

        // PAPER 5.4 Classes: each class groups the data of one thing (an account / a student record)
        private class Account
        {
            public string Username, Password, Role, StudentID, FullName, Course, VerificationDetail;
            public string Status; // Pending, Approved, Rejected
        }

        // One-time code the admin gives to a teacher so the teacher can register on their own
        private class InviteCode
        {
            public string Code, UsedBy;   // UsedBy stays empty until a teacher registers with the code
            public bool Used;
        }

        private class StudentRecord
        {
            public string StudentID, FullName, Course, YearLevel, Status, Grades;
        }

        public MainForm()
        {
            Text = "Student Information Management System";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1100, 700);
            MinimumSize = new Size(900, 580);
            BackColor = Cream;
            Font = new Font("PT Root UI", 10);

            accounts.Add(new Account
            {
                Username = InitialAdminUsername,
                Password = InitialAdminPassword,
                Role = "Admin",
                FullName = "System Administrator",
                Status = "Approved"
            });

            // Sample student record so the student/teacher screens have a starting example.
            // These two are only used if MySQL cannot be reached; otherwise the database data replaces them
            students.Add(new StudentRecord
            {
                StudentID = "SCC-0001",
                FullName = "Sample Student",
                Course = "BSCS",
                YearLevel = "1st Year",
                Status = "Active",
                Grades = "Not yet encoded"
            });

            LoadFromDatabase();   // PAPER 7.2 reads saved students, accounts and invite codes from MySQL
            ShowWelcome();
        }
        #endregion

        #region Invite Code Generator  [PAPER 5.1]
        // Makes a code like T-4K9Q. Look-alike characters (0/O, 1/I) are left out so it is easy to read out loud
        // PAPER 5.1 Loops: a for loop builds the 4 characters; do/while repeats if the code already exists
        private string NewInviteCode()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            string code;
            do
            {
                char[] part = new char[4];
                for (int i = 0; i < part.Length; i++)
                    part[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
                code = "T-" + new string(part);
            } while (inviteCodes.Any(c => c.Code == code));
            return code;
        }
        #endregion

        #region 9. MySQL Database  [PAPER 7.2]
        /* PAPER 7.2 How the database works in this app:
           - While the app runs, students/accounts/invite codes live in the lists (fast and simple)
           - When the app starts, LoadFromDatabase() fills those lists from MySQL
           - After every change (add, edit, delete, approve, register), SaveToDatabase() saves them to MySQL
           - databaseAvailable (declared in region 1) becomes true only if MySQL loaded successfully

           LoadFromDatabase runs once at startup. If MySQL cannot be reached, the app still works but keeps data in memory only */
        private void LoadFromDatabase()
        {
            try
            {
                List<StudentRecord> loadedStudents = new List<StudentRecord>();
                List<Account> loadedAccounts = new List<Account>();
                List<InviteCode> loadedCodes = new List<InviteCode>();

                using (MySqlConnection conn = new MySqlConnection(MySqlConnectionString))
                {
                    conn.Open();

                    using (MySqlCommand cmd = new MySqlCommand("SELECT * FROM students", conn))
                    using (MySqlDataReader reader = cmd.ExecuteReader())
                    {
                        // PAPER 5.1 Loop: read the table one row at a time
                        while (reader.Read())
                            loadedStudents.Add(new StudentRecord
                            {
                                StudentID = ReadText(reader, "student_id"),
                                FullName = ReadText(reader, "full_name"),
                                Course = ReadText(reader, "course"),
                                YearLevel = ReadText(reader, "year_level"),
                                Status = ReadText(reader, "status"),
                                Grades = ReadText(reader, "grades")
                            });
                    }

                    using (MySqlCommand cmd = new MySqlCommand("SELECT * FROM accounts", conn))
                    using (MySqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            loadedAccounts.Add(new Account
                            {
                                Username = ReadText(reader, "username"),
                                Password = ReadText(reader, "password"),
                                Role = ReadText(reader, "role"),
                                StudentID = ReadText(reader, "student_id"),
                                FullName = ReadText(reader, "full_name"),
                                Course = ReadText(reader, "course"),
                                VerificationDetail = ReadText(reader, "verification_detail"),
                                Status = ReadText(reader, "status")
                            });
                    }

                    using (MySqlCommand cmd = new MySqlCommand("SELECT * FROM invite_codes", conn))
                    using (MySqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            loadedCodes.Add(new InviteCode
                            {
                                Code = ReadText(reader, "code"),
                                UsedBy = ReadText(reader, "used_by"),
                                Used = reader["used"] != DBNull.Value && Convert.ToBoolean(reader["used"])
                            });
                    }
                }

                // Everything was read successfully, so now replace the starter data in memory
                students.Clear(); students.AddRange(loadedStudents);
                accounts.Clear(); accounts.AddRange(loadedAccounts);
                inviteCodes.Clear(); inviteCodes.AddRange(loadedCodes);

                // [PAPER 5.1] Conditionals: the admin account must always exist, even if the table was emptied
                if (!accounts.Any(a => a.Role == "Admin"))
                    accounts.Add(new Account
                    {
                        Username = InitialAdminUsername,
                        Password = InitialAdminPassword,
                        Role = "Admin",
                        FullName = "System Administrator",
                        Status = "Approved"
                    });

                databaseAvailable = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not connect to MySQL, so the app will run WITHOUT saving your data.\n\nReason: " + ex.Message, "SIMS");
            }
        }

        /* Called after every change. It replaces the table contents with what is currently in memory
           (simple and safe for a small school project). The transaction makes it all-or-nothing */
        private void SaveToDatabase()
        {
            if (!databaseAvailable) return;
            try
            {
                using (MySqlConnection conn = new MySqlConnection(MySqlConnectionString))
                {
                    conn.Open();
                    using (MySqlTransaction tx = conn.BeginTransaction())
                    {
                        RunSql(conn, tx, "DELETE FROM students");
                        RunSql(conn, tx, "DELETE FROM accounts");
                        RunSql(conn, tx, "DELETE FROM invite_codes");

                        foreach (StudentRecord s in students)
                            RunSql(conn, tx, "INSERT INTO students (student_id, full_name, course, year_level, status, grades) " +
                                "VALUES (@p0, @p1, @p2, @p3, @p4, @p5)",
                                s.StudentID, s.FullName, s.Course, s.YearLevel, s.Status, s.Grades);

                        foreach (Account a in accounts)
                            RunSql(conn, tx, "INSERT INTO accounts (username, password, role, student_id, full_name, course, verification_detail, status) " +
                                "VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7)",
                                a.Username, a.Password, a.Role, a.StudentID, a.FullName, a.Course, a.VerificationDetail, a.Status);

                        foreach (InviteCode c in inviteCodes)
                            RunSql(conn, tx, "INSERT INTO invite_codes (code, used, used_by) VALUES (@p0, @p1, @p2)",
                                c.Code, c.Used, c.UsedBy);

                        tx.Commit();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save to MySQL: " + ex.Message, "SIMS");
            }
        }

        /* PAPER 5.2 Function with a variable number of parameters (params).
         The @p0, @p1... values are SQL parameters, which keep whatever the user types safe from SQL injection */
        private void RunSql(MySqlConnection conn, MySqlTransaction tx, string sql, params object[] values)
        {
            using (MySqlCommand cmd = new MySqlCommand(sql, conn, tx))
            {
                for (int i = 0; i < values.Length; i++)
                    cmd.Parameters.AddWithValue("@p" + i, values[i] ?? DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        // Reads one text column; an empty (NULL) value becomes ""
        private string ReadText(MySqlDataReader reader, string column)
        {
            object value = reader[column];
            return value == DBNull.Value ? "" : Convert.ToString(value);
        }
        #endregion
    }
}
