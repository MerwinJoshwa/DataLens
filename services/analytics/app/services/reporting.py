from __future__ import annotations

import csv
from datetime import datetime, timezone
from pathlib import Path

from fpdf import FPDF
from fpdf.enums import XPos, YPos

from app.schemas.contracts import ReportRenderRequest, ReportRenderResponse


def _ascii_safe(text: object) -> str:
    return str(text).encode("latin-1", "replace").decode("latin-1")


def render_report(output_path: Path, request: ReportRenderRequest) -> ReportRenderResponse:
    output_path.parent.mkdir(parents=True, exist_ok=True)

    if request.format == "CSV":
        with output_path.open("w", newline="", encoding="utf-8") as fp:
            columns = request.table_columns or (
                list(request.table_rows[0].keys()) if request.table_rows else ["metric", "value"]
            )
            writer = csv.DictWriter(fp, fieldnames=columns)
            writer.writeheader()
            if request.table_rows:
                for row in request.table_rows:
                    writer.writerow({k: row.get(k, "") for k in columns})
            else:
                for key, val in request.summary_metrics.items():
                    writer.writerow({"metric": key, "value": val})
    else:
        pdf = FPDF()
        pdf.set_auto_page_break(auto=True, margin=15)
        pdf.add_page()

        # Header band
        pdf.set_fill_color(15, 118, 110)  # Teal #0F766E
        pdf.rect(0, 0, 210, 28, style="F")
        pdf.set_text_color(255, 255, 255)
        pdf.set_font("Helvetica", "B", 16)
        pdf.set_xy(12, 7)
        pdf.cell(0, 8, _ascii_safe(f"DataLens  |  {request.title}"), new_x=XPos.LMARGIN, new_y=YPos.NEXT)
        pdf.set_font("Helvetica", "", 9)
        pdf.set_xy(12, 16)
        generated_at = datetime.now(timezone.utc).strftime("%Y-%m-%d %H:%M UTC")
        pdf.cell(
            0,
            6,
            _ascii_safe(
                f"{request.organization_name}  •  Dataset: {request.dataset_name}  •  Generated {generated_at} by {request.generated_by}"
            ),
            new_x=XPos.LMARGIN,
            new_y=YPos.NEXT,
        )

        # Summary KPIs
        pdf.set_y(36)
        pdf.set_text_color(28, 25, 23)
        pdf.set_font("Helvetica", "B", 12)
        pdf.cell(0, 8, _ascii_safe("Executive Summary"), new_x=XPos.LMARGIN, new_y=YPos.NEXT)
        pdf.set_draw_color(231, 229, 228)
        pdf.line(12, pdf.get_y(), 198, pdf.get_y())
        pdf.ln(3)

        pdf.set_font("Helvetica", "", 10)
        for key, val in request.summary_metrics.items():
            pdf.set_font("Helvetica", "B", 9)
            pdf.cell(65, 7, _ascii_safe(key.replace("_", " ").title()), border=0)
            pdf.set_font("Helvetica", "", 9)
            pdf.cell(0, 7, _ascii_safe(val), new_x=XPos.LMARGIN, new_y=YPos.NEXT)

        # Key Highlights
        if request.highlights:
            pdf.ln(4)
            pdf.set_font("Helvetica", "B", 12)
            pdf.cell(0, 8, _ascii_safe("Key Insights"), new_x=XPos.LMARGIN, new_y=YPos.NEXT)
            pdf.line(12, pdf.get_y(), 198, pdf.get_y())
            pdf.ln(2)
            pdf.set_font("Helvetica", "", 9)
            for item in request.highlights:
                pdf.multi_cell(0, 6, _ascii_safe(f"- {item}"))

        # Data Table
        if request.table_rows:
            pdf.ln(4)
            pdf.set_font("Helvetica", "B", 12)
            pdf.cell(0, 8, _ascii_safe("Detailed Breakdown"), new_x=XPos.LMARGIN, new_y=YPos.NEXT)
            pdf.line(12, pdf.get_y(), 198, pdf.get_y())
            pdf.ln(2)

            cols = (request.table_columns or list(request.table_rows[0].keys()))[:6]
            col_w = 186.0 / max(len(cols), 1)
            pdf.set_fill_color(245, 245, 244)
            pdf.set_font("Helvetica", "B", 8)
            for col in cols:
                pdf.cell(col_w, 7, _ascii_safe(col[:20]), border=1, fill=True)
            pdf.ln()

            pdf.set_font("Helvetica", "", 8)
            for row in request.table_rows[:45]:
                for col in cols:
                    pdf.cell(col_w, 6, _ascii_safe(str(row.get(col, ""))[:22]), border=1)
                pdf.ln()

        pdf.output(str(output_path))

    return ReportRenderResponse(
        output_storage_key=request.output_storage_key,
        file_size_bytes=output_path.stat().st_size,
        format=request.format,
    )
