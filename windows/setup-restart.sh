#!/bin/bash
# Run once in WSL, using the existing trusted SSH connection to this Pi.
set -eu
pi=jschuve@192.168.1.105
profile=$(powershell.exe -NoProfile -Command '$env:USERPROFILE' | tr -d '\r\n')
key="$(wslpath "$profile")/.ssh/station_restart"
mkdir -p "$(dirname "$key")"
if [ ! -f "$key" ]; then
    ssh-keygen.exe -q -t ed25519 -N "" -C station-restart -f "$(wslpath -w "$key")"
fi
# Pin the same Pi identity for Wi-Fi, direct Ethernet and USB.
hostkey=$(ssh -o StrictHostKeyChecking=yes -o BatchMode=yes "$pi" cat /etc/ssh/ssh_host_ed25519_key.pub)
printf 'station-pi %s\n' "$hostkey" > "$key.hosts"

# Replace only the previous restricted rule for this same public key.
previous='restrict,command="case \"$SSH_ORIGINAL_COMMAND\" in restart-pi) exec /usr/bin/sudo -n /usr/bin/systemctl reboot ;; check) exec /usr/bin/sudo -n -l /usr/bin/systemctl reboot ;; *) exit 1 ;; esac"'
rule='restrict,command="case \"$SSH_ORIGINAL_COMMAND\" in restart-pi) exec /usr/bin/sudo -n /usr/bin/systemctl reboot ;; shutdown-pi) exec /usr/bin/sudo -n /usr/bin/systemctl poweroff ;; check-shutdown) exec /usr/bin/sudo -n -l /usr/bin/systemctl poweroff ;; check) exec /usr/bin/sudo -n -l /usr/bin/systemctl reboot ;; *) exit 1 ;; esac"'
public=$(tr -d '\r\n' < "$key.pub")
printf '%s\n' "$previous $public" "$rule $public" |
    ssh -o StrictHostKeyChecking=yes -o BatchMode=yes "$pi" '
        set -eu
        read -r previous
        read -r rule
        file=~/.ssh/authorized_keys
        if grep -Fxq "$rule" "$file"; then exit 0; fi
        temp=$(mktemp ~/.ssh/station.XXXXXX)
        while IFS= read -r line || [ -n "$line" ]; do
            if [ "$line" != "$previous" ]; then printf "%s\n" "$line"; fi
        done < "$file" > "$temp"
        printf "%s\n" "$rule" >> "$temp"
        mv "$temp" "$file"
    '
