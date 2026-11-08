# Stage 1: Build Rust Application (Fast multi-unit compilation)
FROM rust:slim AS build
WORKDIR /usr/src/matching_service

RUN apt-get update && apt-get install -y --no-install-recommends g++ make && rm -rf /var/lib/apt/lists/*

COPY Cargo.toml Cargo.lock* ./
COPY src ./src

RUN cargo build --release

# Stage 2: Runtime
FROM debian:bookworm-slim AS final
WORKDIR /app

RUN apt-get update && apt-get install -y --no-install-recommends \
    ca-certificates \
    libstdc++6 \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /usr/src/matching_service/target/release/matching_service /app/matching_service

EXPOSE 5200
ENV PORT=5200

ENTRYPOINT ["/app/matching_service"]
