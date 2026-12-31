using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace CloudCampus
{
    public partial class CustomerInvoices : Page
    {

        protected string FormatOrderCode(object idObj, object createdObj)
        {
            return EntityCode.InvoiceCode(idObj, createdObj);
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            AuthHelper.RequireRole(Roles.Customer, Roles.Technician, Roles.Admin);
            gv.DataSource = DataAccess.Query(
                "SELECT TOP (200) * FROM Invoices WHERE UserId=@uid ORDER BY InvoiceId DESC",
                DataAccess.Param("@uid", AuthHelper.CurrentUserId.Value));
            gv.DataBind();
        }
    }
}
