-- Inspired by YunoTheAlien's Tamagotchi & Neoni companion concepts.
CREATE TABLE IF NOT EXISTS device_treats (
  device TEXT NOT NULL,
  treat INTEGER NOT NULL,
  count INTEGER NOT NULL DEFAULT 0,
  last_at INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (device, treat)
);
