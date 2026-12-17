export const USER_ROLE = {
  COMPANY_ADMIN: 1,
  EMPLOYEE: 2
};

export const USER_ROLE_LABELS = {
  [USER_ROLE.COMPANY_ADMIN]: "Company Admin",
  [USER_ROLE.EMPLOYEE]: "Employee"
};

export const DOCUMENT_STATUS = {
  UPLOADED: 1,
  PROCESSING: 2,
  PROCESSED: 3,
  FAILED: 4,
  REJECTED: 5
};

export const DOCUMENT_STATUS_META = {
  [DOCUMENT_STATUS.UPLOADED]: { label: "Uploaded", tone: "info" },
  [DOCUMENT_STATUS.PROCESSING]: { label: "Processing", tone: "warning" },
  [DOCUMENT_STATUS.PROCESSED]: { label: "Processed", tone: "success" },
  [DOCUMENT_STATUS.FAILED]: { label: "Failed", tone: "danger" },
  [DOCUMENT_STATUS.REJECTED]: { label: "Rejected", tone: "danger" }
};

export const MESSAGE_ROLE = {
  USER: 1,
  ASSISTANT: 2
};

export const MAX_PDF_BYTES = 10 * 1024 * 1024;
