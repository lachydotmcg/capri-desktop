ALTER TABLE codes ADD COLUMN share TEXT;
ALTER TABLE codes ADD COLUMN device TEXT;
ALTER TABLE codes ADD COLUMN day TEXT;
ALTER TABLE codes ADD COLUMN address TEXT;
ALTER TABLE codes ADD COLUMN network TEXT;
ALTER TABLE codes ADD COLUMN redemption TEXT;
ALTER TABLE codes ADD COLUMN request_limit INTEGER NOT NULL DEFAULT 0;

CREATE UNIQUE INDEX codes_redemption ON codes (redemption);
CREATE INDEX codes_max_device ON codes (device, expires) WHERE kind = 'max';
CREATE INDEX codes_max_device_day ON codes (device, day) WHERE kind = 'max';
CREATE INDEX codes_max_address_day ON codes (address, day) WHERE kind = 'max';
CREATE INDEX codes_max_network_day ON codes (network, day) WHERE kind = 'max';
CREATE INDEX codes_max_day_share ON codes (day, share) WHERE kind = 'max';

CREATE TABLE max_devices (
  id TEXT PRIMARY KEY NOT NULL,
  public_key TEXT UNIQUE NOT NULL,
  created INTEGER NOT NULL,
  address TEXT NOT NULL
);
CREATE INDEX max_devices_address_created ON max_devices (address, created);

CREATE TABLE max_proofs (
  device TEXT NOT NULL,
  nonce TEXT NOT NULL,
  expires INTEGER NOT NULL,
  PRIMARY KEY (device, nonce)
);
CREATE INDEX max_proofs_expires ON max_proofs (expires);

CREATE TABLE max_spend (
  month TEXT NOT NULL,
  share TEXT NOT NULL,
  spent INTEGER NOT NULL DEFAULT 0,
  max_spent INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (month, share)
);

CREATE TRIGGER codes_max_insert BEFORE INSERT ON codes
WHEN NEW.kind = 'max' AND (
  typeof(NEW.budget) <> 'integer' OR NEW.budget <= 0 OR
  typeof(NEW.expires) <> 'integer' OR NEW.expires <= NEW.created OR NEW.expires <= 0 OR
  NEW.share IS NULL OR NEW.share NOT IN ('staff', 'giveaway') OR
  NEW.device IS NULL OR NEW.day IS NULL OR NEW.address IS NULL OR NEW.network IS NULL OR NEW.redemption IS NULL OR
  NEW.request_limit NOT IN (150, 600)
)
BEGIN
  SELECT RAISE(ABORT, 'Invalid Max pass');
END;

CREATE TRIGGER codes_max_update BEFORE UPDATE OF kind, budget, expires, created, share, device, day, address, network, redemption, request_limit ON codes
WHEN NEW.kind = 'max' AND (
  typeof(NEW.budget) <> 'integer' OR NEW.budget <= 0 OR
  typeof(NEW.expires) <> 'integer' OR NEW.expires <= NEW.created OR NEW.expires <= 0 OR
  NEW.share IS NULL OR NEW.share NOT IN ('staff', 'giveaway') OR
  NEW.device IS NULL OR NEW.day IS NULL OR NEW.address IS NULL OR NEW.network IS NULL OR NEW.redemption IS NULL OR
  NEW.request_limit NOT IN (150, 600)
)
BEGIN
  SELECT RAISE(ABORT, 'Invalid Max pass');
END;
