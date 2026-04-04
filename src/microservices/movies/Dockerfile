FROM golang:1.23 AS builder

WORKDIR /app

ENV GOPROXY=direct
ENV GOSUMDB=off

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates git \
    && rm -rf /var/lib/apt/lists/*

RUN git config --global http.sslVerify false

# Copy go mod and sum files
COPY go.mod ./

# Download all dependencies
RUN go mod download

# Copy the source code
COPY . .

# Build the application
RUN CGO_ENABLED=0 GOOS=linux go build -a -installsuffix cgo -o movies-service .

# Use a minimal runtime image for the final application
FROM scratch

WORKDIR /

# Copy the binary from builder
COPY --from=builder /app/movies-service /movies-service

# Expose the application port
EXPOSE 8081

# Command to run the executable
CMD ["/movies-service"]
