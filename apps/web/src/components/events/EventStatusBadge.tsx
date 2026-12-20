import type { EventStatus } from "@/types/api";

const STATUS_STYLES: Record<EventStatus, string> = {
  Draft: "bg-stone-100 text-stone-700 border-stone-200",
  Active: "bg-emerald-50 text-emerald-800 border-emerald-200",
  Closed: "bg-amber-50 text-amber-800 border-amber-200",
  Archived: "bg-stone-100 text-stone-600 border-stone-200",
  DeletionPending: "bg-red-50 text-red-700 border-red-200",
  Deleted: "bg-red-100 text-red-800 border-red-200"
};

export function EventStatusBadge({ status }: { status: EventStatus }) {
  return (
    <span
      className={`inline-flex items-center rounded-full border px-2.5 py-0.5 text-xs font-medium ${STATUS_STYLES[status]}`}
    >
      {status === "DeletionPending" ? "Deleting" : status}
    </span>
  );
}
