#!/bin/bash
# Stop native PostgreSQL if running
sudo service postgresql stop 2>/dev/null

# Wait for port to be free
while ss -tlnp 2>/dev/null | grep -q 5432; do sleep 1; done

# Start application infrastructure and the complete observability stack
cd /mnt/d/Projects/blogs
docker compose -f docker-compose.infrastructure.yml up -d --remove-orphans

echo "Waiting for PostgreSQL to be healthy..."
sleep 5
docker compose -f docker-compose.infrastructure.yml logs postgres | tail -5

echo "Conduktor Console: http://localhost:8090"
echo "Grafana:           http://localhost:3001"
echo "Prometheus:        http://localhost:9090"
echo "Alertmanager:      http://localhost:9093"
