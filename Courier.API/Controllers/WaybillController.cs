using Courier.API.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;

namespace Courier.API.Controllers
{
    public class WaybillController : Controller
    {
        private readonly AppDbContext _context;

        public WaybillController(AppDbContext context)
        {
            _context = context;
        }

        [HttpPost("request")]
        public async Task<IActionResult> CreateRequest([FromBody] WaybillRequest request)
        {
            request.Status = "Pending";
            request.RequestedDate = DateTime.UtcNow;

            _context.WaybillRequests.Add(request);
            await _context.SaveChangesAsync();

            return Ok(request);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("approve/{id}")]
        public async Task<IActionResult> ApproveRequest(int id)
        {
            var request = await _context.WaybillRequests.FindAsync(id);

            if (request == null)
                return NotFound();

            var year = DateTime.Now.Year;
            var branchId = 1; 

            var sequence = await _context.WaybillSequences
                .FirstOrDefaultAsync(x => x.BranchId == branchId && x.Year == year);

            if (sequence == null)
            {
                sequence = new WaybillSequence
                {
                    BranchId = branchId,
                    Year = year,
                    LastNumber = 0
                };

                _context.WaybillSequences.Add(sequence);
            }

            var waybills = new List<Waybill>();

            int start = sequence.LastNumber + 1;

            for (int i = 0; i < request.NoOfWaybills; i++)
            {
                int number = start + i;

                string barcode = $"{branchId}{year}{number.ToString("D6")}";

                waybills.Add(new Waybill
                {
                    Barcode = barcode,
                    ClientId = request.ClientId,
                    WaybillRequestId = request.Id
                });
            }

            sequence.LastNumber += request.NoOfWaybills;

            request.FromBarcode = waybills.First().Barcode;
            request.ToBarcode = waybills.Last().Barcode;
            request.NoOfBarcodes = request.NoOfWaybills;
            request.Status = "Done";
            request.ConfirmDate = DateTime.UtcNow;

            _context.Waybills.AddRange(waybills);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                request.FromBarcode,
                request.ToBarcode,
                Count = waybills.Count
            });
        }
    }
}
