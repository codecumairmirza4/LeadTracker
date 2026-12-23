# LeadTrack

LeadTrack is a Blazor Web App for departmental lead tracking, lead capture and follow-up management. It uses interactive server rendering and Entity Framework Core 10 with Oracle's MySQL provider. Departments and capture pages extend the original schema.

## Run the Windows demo

Open this folder in VS Code. Press `Ctrl+Shift+P`, choose **Tasks: Run Task**, and select **LeadTrack: Run demo**. You can also run this from the integrated terminal:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File Scripts/Start-Demo.ps1
```

Open **https://localhost:7042**. The task uses the installed `mysql.exe` and `mysqld.exe` to start an isolated instance on `127.0.0.1:3307`. The working database and generated connection string are stored under the ignored `.local` folder. The first run creates the schema and sample records. Later runs keep your edits. ASP.NET Core uses its local HTTPS development certificate.

| Role | Demo email | Available work |
| --- | --- | --- |
| Administrator | `admin@leadtrack.demo` | All departments and leads, administrator inbox, employee accounts, and any capture page |
| Digital Marketing head | `manager@leadtrack.demo` | Digital Marketing leads and reports, shared pickup, employee assignment and Digital Marketing capture pages |
| Second Digital Marketing head | `manager2@leadtrack.demo` | The same Digital Marketing department as the first head |
| Field Marketing head | `fieldmanager@leadtrack.demo` | Field Marketing leads and reports, shared pickup, employee assignment and Field Marketing capture pages |
| Digital Marketing employee | `employee@leadtrack.demo` | Own assigned leads, status and notes, activities, assigned follow-ups and simulated conversations |
| Field Marketing employee | `noor@leadtrack.demo` | Own assigned Field Marketing leads |

All demo accounts use **`LeadTrack!2026`**. The login buttons fill common demo credentials. The database includes fictional leads, activity history, follow-ups and a sample conversation. Dates and times are displayed in Asia/Karachi. Monetary figures are sample USD amounts.

## Demonstrate lead intake

1. Open the [demo website pop-up](https://localhost:7042/capture/general-website) in a private browser window. Click **Open enquiry form**, then submit a fictional enquiry. It appears under **Leads → Administrator inbox**. As the administrator, choose **Route** and select a department.
2. Sign in as that department's head. Open **Leads → Department leads**, choose **Assign**, select an active marketing employee, and save. Sign in as that employee to see the assigned lead.
3. Submit the [demo social media ad](https://localhost:7042/capture/digital-social). Its lead goes straight to Digital Marketing, with source **Social Media** and no employee assigned yet.
4. Open **Capture pages → Create capture page** to generate another link. Administrators choose between the review inbox and any department. Department heads publish directly to their own department. The two layouts simulate a website pop-up and a social ad without using any external advertising account.

Manual leads added by the administrator enter **Shared pickup**, where a department head can pick them for their own department. Leads manually added by a department head go straight to that department. Marketing employees see only their assigned leads. Administrators can also route leads and assign employees directly. Team membership is managed under **More → Departments** and **More → Employee management**.

## Use another MySQL database

Create a dedicated database and an app account with permission to create the initial tables and to read and update data in that database. Configure `ConnectionStrings:LeadTrack` using .NET user secrets or the environment variable `ConnectionStrings__LeadTrack`. Set `LeadTrack__SeedDemo=false` for a fresh non-demo database. Set `LeadTrack__AdminEmail` and `LeadTrack__AdminPassword` (at least 10 characters) on the first launch to create the initial administrator. Use `dotnet run --launch-profile https`.

Database entities and demo initialization live in `Data/`. Role-scoped reads and writes are in `Services/`, and the UI is in `Components/`. Conversations are stored as local simulations. Archived leads and their related records remain in MySQL and are hidden from active workspace views.
