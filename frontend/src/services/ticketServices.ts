
import type { Ticket, TicketStatus } from "../data/tickets";

const API_URL = "http://localhost:5168/api/parkingviolations";

interface ParkingViolationResponse {
  id: number;
  vehicleId: number | null;
  studentId: string;
  violatorName: string;
  licensePlate: string;
  state: string;
  parkingPassId?: string;
  vehicleMake: string;
  vehicleModel: string;
  vehicleColor: string;
  violationType: string;
  location: string;
  fineAmount: number;
  dateIssued: string;
  appealRequestedAt: string | null;
  appealDecision: "approved" | "denied" | null;
  appealDecidedAt: string | null;
  notes: string;
  officerId: string;
  officerName: string;
  createdById: string;
  status: string;
}

export interface CreateTicketRequest {
  studentId: string;
  violatorName: string;
  licensePlate: string;
  state: string;
  parkingPassId?: string;
  vehicleMake: string;
  vehicleModel: string;
  vehicleColor: string;
  violationType: string;
  location: string;
  fineAmount: number;
  notes: string;
  officerId: string;
  officerName: string;
  createdById: string;
  status: "draft" | "issued";
}

export interface UpdateTicketRequest
  extends Omit<CreateTicketRequest, "status" | "createdById"> {
  status: TicketStatus;
  appealRequestedAt?: string | null;
}

function normalizeUtcDate(date: string): string {
  return /(?:Z|[+-]\d{2}:\d{2})$/i.test(date)
    ? date
    : `${date}Z`;
}

function mapTicket(violation: ParkingViolationResponse): Ticket {
  return {
    id: String(violation.id),
    plate: violation.licensePlate,
    state: violation.state,
    parkingPassId: violation.parkingPassId,
    studentId: violation.studentId,
    violatorName: violation.violatorName,
    violation: violation.violationType,
    location: violation.location,
    fine: violation.fineAmount,
    issuedAt: normalizeUtcDate(violation.dateIssued),    
    appealRequestedAt: violation.appealRequestedAt
      ? normalizeUtcDate(violation.appealRequestedAt)
      : null,

    appealDecision: violation.appealDecision,

    appealDecidedAt: violation.appealDecidedAt
      ? normalizeUtcDate(violation.appealDecidedAt)
      : null,
    officerId: violation.officerId,
    officerName: violation.officerName,
    createdById: violation.createdById,
    status: violation.status as TicketStatus,
    notes: violation.notes,
    vehicleMake: violation.vehicleMake,
    vehicleModel: violation.vehicleModel,
    vehicleColor: violation.vehicleColor,
  };
}

export async function getTickets(): Promise<Ticket[]> {
  const response = await fetch(API_URL);

  if (!response.ok) {
    throw new Error("Failed to load parking tickets.");
  }

  const violations: ParkingViolationResponse[] = await response.json();

  return violations.map(mapTicket);
}

export async function createTicket(
  ticket: CreateTicketRequest
): Promise<Ticket> {
  const response = await fetch(API_URL, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
    },
    body: JSON.stringify(ticket),
  });

  if (!response.ok) {
    const error = await response.json().catch(() => null);

    throw new Error(
      error?.message ?? "Failed to save parking ticket."
    );
  }

  const savedTicket: ParkingViolationResponse = await response.json();

  return mapTicket(savedTicket);
}


export async function updateTicket(
  id: string,
  ticket: UpdateTicketRequest
): Promise<Ticket> {
  console.log("Updating ticket:", id, JSON.stringify(ticket));
  const response = await fetch(`${API_URL}/${id}`, {
    method: "PUT",
    headers: {
      "Content-Type": "application/json",
    },
    body: JSON.stringify(ticket),
  });

  if (!response.ok) {
    const error = await response.json().catch(() => null);

    throw new Error(
      error?.message ?? "Failed to update parking ticket."
    );
  }

  const updatedTicket: ParkingViolationResponse =
    await response.json();

  return mapTicket(updatedTicket);
}
